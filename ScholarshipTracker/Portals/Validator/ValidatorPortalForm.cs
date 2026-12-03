using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;
using ScholarshipTracker.WinForms.Shared;

namespace ScholarshipTracker.WinForms.Portals.Validator
{
    public class ValidatorPortalForm : RoleWorkspaceForm
    {
        private readonly DatabaseRepository _repo = new();

        public ValidatorPortalForm(string name, string initials, long authenticatedAccountId)
            : base("Validator", name, initials, authenticatedAccountId) { }

        protected override System.Collections.Generic.IEnumerable<(string Section, string Key, string Label)> GetNavigationItems() => new[]
        {
            ("Workspace", "Dashboard", "Dashboard"),
            ("Workspace", "Documents", "Documents"),
            ("Workspace", "Applicant Information", "Applicant Information"),
            ("Workspace", "Report to Admin", "Report to Admin"),
            ("Workspace", "Notifications", "Notifications")
        };

        protected override Control BuildPageContent(string navKey)
        {
            return navKey switch
            {
                "Documents" => BuildDocumentValidationView(),
                "Applicant Information" => BuildApplicantInformationView(),
                "Report to Admin" => BuildReportAdminView(),
                "Notifications" => BuildNotificationsView(),
                _ => BuildDashboardView()
            };
        }

        private Control BuildDashboardView()
        {
            var p = new Panel { AutoScroll = true };
            var docs = _repo.GetAllDocumentsForValidator(AuthenticatedAccountId);
            var activeDocs = _repo.GetDocumentsForValidator(AuthenticatedAccountId);
            int pending = activeDocs.Count(d => d.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase) || d.Status.Equals("Submitted", StringComparison.OrdinalIgnoreCase));
            int verified = docs.Count(d => d.Status.Equals("Verified", StringComparison.OrdinalIgnoreCase));
            int correction = docs.Count(d => d.Status.Contains("correction", StringComparison.OrdinalIgnoreCase));

            string[][] kpis =
            {
                new[] { "AWAITING REVIEW", pending.ToString(), "Pending or submitted documents" },
                new[] { "VERIFIED", verified.ToString(), "Approved documents in DB" },
                new[] { "NEEDS CORRECTION", correction.ToString(), "Waiting on applicants" },
                new[] { "DOCUMENTS ON FILE", docs.Count.ToString(), "Total dbo.Document records" }
            };
            // KPI cards share the page width (fixed 290px steps overflowed the content area on normal window sizes).
            const int kpiGap = 16;
            var kpiCards = new List<Panel>();
            for (int i = 0; i < kpis.Length; i++)
            {
                var c = CreateCard(0, 0, 274, 160);
                c.Controls.Add(CreateValidatorWrappedLabel(kpis[i][0], new Font("Segoe UI", 7.8f, FontStyle.Bold), ThemeManager.TextSecondary, 242, new Point(16, 14)));
                c.Controls.Add(CreateValidatorWrappedLabel(kpis[i][1], new Font("Segoe UI", 20f, FontStyle.Bold), ThemeManager.TextPrimary, 242, new Point(16, 40)));
                c.Controls.Add(CreateValidatorWrappedLabel(kpis[i][2], new Font("Segoe UI", 8.2f), ThemeManager.TextSecondary, 242, new Point(16, 88)));
                kpiCards.Add(c);
                p.Controls.Add(c);
            }

            void LayoutKpis()
            {
                int width = Math.Max(1, p.ClientSize.Width);
                int cardWidth = Math.Max(150, (width - kpiGap * (kpiCards.Count - 1)) / kpiCards.Count);
                for (int i = 0; i < kpiCards.Count; i++)
                {
                    kpiCards[i].SetBounds(i * (cardWidth + kpiGap), 0, cardWidth, 160);
                    foreach (Label label in kpiCards[i].Controls.OfType<Label>())
                        label.MaximumSize = new Size(Math.Max(1, cardWidth - 32), 0);
                }
            }
            p.SizeChanged += (s, e) => LayoutKpis();
            LayoutKpis();

            var queue = CreateCard(0, 178, 760, 500, "Validation queue (active documents)", "Documents awaiting review");
            var queueGrid = new DataGridView
            {
                Location = new Point(16, 62),
                Size = new Size(728, 420),
                BackgroundColor = ThemeManager.CardBg,
                BorderStyle = BorderStyle.FixedSingle,
                RowHeadersVisible = false,
                ReadOnly = true,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                DataSource = activeDocs
            };
            ConfigureGridColumns(queueGrid,
                ("DocumentId", "ID"),
                ("FileName", "File"),
                ("DocType", "Document type"),
                ("Applicant", "Applicant"),
                ("Uploaded", "Uploaded"),
                ("Status", "Status"),
                ("HasStoredFile", "Stored file"));
            queue.Controls.Add(queueGrid);
            p.Controls.Add(queue);

            var act = CreateCard(778, 178, 374, 500, "Recent validation activity", "Latest records from ScholarshipTrackerDB");
            var recent = docs.Take(4).Select(d => $"{d.DocType} · {d.Applicant} ({d.Status})").ToList();
            int activityY = 76;
            foreach (string activity in recent)
            {
                var activityLabel = CreateValidatorWrappedLabel("• " + activity, new Font("Segoe UI", 8.8f), ThemeManager.TextPrimary, 342, new Point(16, activityY));
                act.Controls.Add(activityLabel);
                activityY = activityLabel.Bottom + 14;
            }
            act.Height = Math.Max(act.Height, activityY + 16);
            p.Controls.Add(act);
            ConfigureResponsiveTablePage(p, queue, queueGrid, act);
            return p;
        }

        private Control BuildDocumentValidationView()
        {
            var p = new Panel { AutoScroll = true };
            var docs = _repo.GetDocumentsForValidator(AuthenticatedAccountId);

            var qCard = CreateCard(0, 0, 420, 700, "Review queue (dbo.Document)", $"{docs.Count} submitted documents");
            var lst = new ListBox
            {
                Location = new Point(16, 64),
                Size = new Size(388, 610),
                DrawMode = DrawMode.OwnerDrawVariable,
                IntegralHeight = false,
                Font = new Font("Segoe UI", 9f),
                BackColor = ThemeManager.InputBg,
                ForeColor = ThemeManager.TextPrimary
            };
            lst.MeasureItem += (s, e) =>
            {
                if (e.Index < 0 || e.Index >= lst.Items.Count) return;
                var textSize = TextRenderer.MeasureText(lst.Items[e.Index]?.ToString() ?? string.Empty, lst.Font,
                    new Size(lst.ClientSize.Width - 16, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
                e.ItemHeight = Math.Max(lst.Font.Height + 10, textSize.Height + 10);
            };
            lst.DrawItem += (s, e) =>
            {
                if (e.Index < 0 || e.Index >= lst.Items.Count) return;
                e.DrawBackground();
                TextRenderer.DrawText(e.Graphics, lst.Items[e.Index]?.ToString() ?? string.Empty, lst.Font,
                    new Rectangle(e.Bounds.Left + 8, e.Bounds.Top + 5, e.Bounds.Width - 16, e.Bounds.Height - 10),
                    (e.State & DrawItemState.Selected) == DrawItemState.Selected ? SystemColors.HighlightText : lst.ForeColor,
                    TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
                if (e.Index < lst.Items.Count - 1)
                {
                    using var separatorPen = new Pen(ThemeManager.BorderColor);
                    e.Graphics.DrawLine(separatorPen, e.Bounds.Left + 8, e.Bounds.Bottom - 1, e.Bounds.Right - 8, e.Bounds.Bottom - 1);
                }
                e.DrawFocusRectangle();
            };
            foreach (var d in docs)
                lst.Items.Add($"{(d.HasStoredFile ? d.FileName : "File unavailable")}\n{d.DocType} · {d.Applicant} · {d.Status}");
            qCard.Controls.Add(lst);
            p.Controls.Add(qCard);

            var docCard = CreateCard(436, 0, 440, 700, "Document Preview", "Select a document from the queue");
            docCard.AutoScroll = true;
            var actionPanel = new FlowLayoutPanel
            {
                Location = new Point(16, 118),
                Size = new Size(400, 40),
                AutoSize = false,
                WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.Transparent,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            var btnOpen = CreateDocumentActionButton("Open", Point.Empty);
            var btnPreview = CreateDocumentActionButton("Preview", Point.Empty);
            var btnDownload = CreateDocumentActionButton("Download", Point.Empty);
            actionPanel.Controls.AddRange(new Control[] { btnOpen, btnPreview, btnDownload });
            var lblPreview = new TextBox
            {
                Location = new Point(16, 170),
                Size = new Size(400, 430),
                Multiline = true,
                ReadOnly = true,
                WordWrap = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 9.5f),
                BackColor = ThemeManager.CardBg,
                ForeColor = ThemeManager.TextPrimary,
                Text = "Select a document on the left to inspect its metadata."
            };
            docCard.Controls.AddRange(new Control[] { actionPanel, lblPreview });
            p.Controls.Add(docCard);

            DocumentItem? selectedDoc = null;
            Button btnVerify = null!;
            bool loadingChecklist = false;
            var checklistBoxes = new List<CheckBox>();
            void UpdatePreview(DocumentItem? d)
            {
                selectedDoc = d;
                bool hasFile = d?.HasStoredFile == true;
                btnOpen.Enabled = btnPreview.Enabled = btnDownload.Enabled = hasFile;
                if (d == null)
                {
                    loadingChecklist = true;
                    foreach (var checkBox in checklistBoxes)
                        checkBox.Checked = false;
                    loadingChecklist = false;
                    btnVerify.Enabled = false;
                    return;
                }

                docCard.Controls.OfType<Label>().First(l => Equals(l.Tag, "CardTitle")).Text = d.DocType;
                docCard.Controls.OfType<Label>().First(l => Equals(l.Tag, "CardSubtitle")).Text = $"{d.Applicant} · Submitted {d.Uploaded} · {d.Status}";
                lblPreview.Text = $@"DOCUMENT RECORD #{d.DocumentId}

Applicant: {d.Applicant} (ID #{d.ApplicantId})
Application: {d.Application}
Document Type: {d.DocType}
File Name: {(hasFile ? d.FileName : "No file stored for this record")}
File Type: {(string.IsNullOrWhiteSpace(d.ContentType) ? "Unknown" : d.ContentType)}
 File Size: {d.SizeLabel}
Submission Date: {d.Uploaded}
Current Status: {d.Status}
Review Feedback: {(string.IsNullOrWhiteSpace(d.Feedback) ? "None" : d.Feedback)}

{(hasFile ? "Read-only access: open, preview, or download." : "This legacy database record has no stored file content.")}";
                bool[] progress;
                try
                {
                    progress = JsonSerializer.Deserialize<bool[]>(d.ChecklistJson) ?? Array.Empty<bool>();
                }
                catch (JsonException)
                {
                    progress = Array.Empty<bool>();
                }
                loadingChecklist = true;
                for (int i = 0; i < checklistBoxes.Count; i++)
                    checklistBoxes[i].Checked = progress.Length == DatabaseRepository.ValidatorChecklistItemCount && progress[i];
                loadingChecklist = false;
                btnVerify.Enabled = checklistBoxes.Count == DatabaseRepository.ValidatorChecklistItemCount && checklistBoxes.All(checkBox => checkBox.Checked);
            }

            DocumentFile? LoadSelectedFile()
            {
                if (selectedDoc == null || !selectedDoc.HasStoredFile)
                    return null;
                return _repo.GetDocumentFileForValidator(AuthenticatedAccountId, selectedDoc.DocumentId);
            }

            btnOpen.Click += (s, e) =>
            {
                try
                {
                    var file = LoadSelectedFile();
                    if (file != null) OpenDocumentFile(file);
                }
                catch (Exception ex) when (ex is InvalidOperationException or IOException or Win32Exception)
                {
                    MessageBox.Show(ex.Message, "Open document", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            btnPreview.Click += (s, e) =>
            {
                try
                {
                    var file = LoadSelectedFile();
                    if (file != null) PreviewDocumentFile(file);
                }
                catch (Exception ex) when (ex is InvalidOperationException or IOException or Win32Exception or ArgumentException)
                {
                    MessageBox.Show(ex.Message, "Preview document", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            btnDownload.Click += (s, e) =>
            {
                try
                {
                    var file = LoadSelectedFile();
                    if (file == null) return;
                    using var saveDialog = new SaveFileDialog { FileName = file.FileName, Title = "Download applicant document" };
                    if (saveDialog.ShowDialog(this) == DialogResult.OK)
                        File.WriteAllBytes(saveDialog.FileName, file.Content);
                }
                catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
                {
                    MessageBox.Show(ex.Message, "Download document", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            var chkCard = CreateCard(892, 0, 400, 700, "Validation checklist", "Complete every item before verification");
            string[] checks =
            {
                "Document is readable and complete",
                "Name matches the applicant record",
                "Issued within the required period",
                "Official stamp or signature present",
                "File format accepted"
            };
            int checklistY = 70;
            foreach (string check in checks)
            {
                var checkBox = new CheckBox
                {
                    Text = check,
                    Location = new Point(16, checklistY),
                    Size = new Size(368, 32),
                    AutoSize = false,
                    CheckAlign = ContentAlignment.TopLeft,
                    TextAlign = ContentAlignment.TopLeft,
                    Font = new Font("Segoe UI", 9f),
                    ForeColor = ThemeManager.TextPrimary,
                    BackColor = Color.Transparent
                };
                checklistBoxes.Add(checkBox);
                chkCard.Controls.Add(checkBox);
                checklistY = checkBox.Bottom + 8;
            }

            var txtRemarks = new TextBox
            {
                PlaceholderText = "Add a note for the applicant. Required when requesting a correction.",
                Multiline = true,
                WordWrap = true,
                ScrollBars = ScrollBars.Vertical,
                Location = new Point(16, checklistY + 8),
                Size = new Size(368, 140),
                Font = new Font("Segoe UI", 9f),
                BackColor = ThemeManager.InputBg,
                ForeColor = ThemeManager.TextPrimary
            };
            chkCard.Controls.Add(txtRemarks);

            btnVerify = new Button
            {
                Text = "✓ Mark as verified",
                Location = new Point(16, txtRemarks.Bottom + 16),
                Size = new Size(168, 40),
                Enabled = false,
                BackColor = ThemeManager.BrandPrimary,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold)
            };
            btnVerify.FlatAppearance.BorderSize = 0;
            btnVerify.Click += (s, e) =>
            {
                if (selectedDoc == null || !checklistBoxes.All(checkBox => checkBox.Checked))
                    return;
                try
                {
                    _repo.UpdateDocumentStatus(AuthenticatedAccountId, selectedDoc.DocumentId, selectedDoc.FileName, "Verified", txtRemarks.Text.Trim());
                    MessageBox.Show($"Document #{selectedDoc.DocumentId} ({selectedDoc.DocType}) marked as Verified.", "Validator");
                    NavigateTo("Documents");
                }
                catch (InvalidOperationException ex)
                {
                    MessageBox.Show(ex.Message, "Document review", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            var btnCorr = new Button
            {
                Text = "Request correction",
                Location = new Point(200, txtRemarks.Bottom + 16),
                Size = new Size(168, 40),
                BackColor = ThemeManager.WarningBg,
                ForeColor = ThemeManager.WarningFg,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold)
            };
            btnCorr.FlatAppearance.BorderSize = 0;
            btnCorr.Click += (s, e) =>
            {
                if (selectedDoc == null) return;
                if (string.IsNullOrWhiteSpace(txtRemarks.Text))
                {
                    MessageBox.Show("Add a note explaining the requested correction.", "Validator");
                    return;
                }
                try
                {
                    _repo.UpdateDocumentStatus(AuthenticatedAccountId, selectedDoc.DocumentId, selectedDoc.FileName, "Returned for Correction", txtRemarks.Text.Trim());
                    MessageBox.Show($"Correction requested for Document #{selectedDoc.DocumentId}.", "Validator");
                    NavigateTo("Documents");
                }
                catch (InvalidOperationException ex)
                {
                    MessageBox.Show(ex.Message, "Document review", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            foreach (var checkBox in checklistBoxes)
            {
                EventHandler handler = null!;
                handler = (s, e) =>
                {
                    if (loadingChecklist || selectedDoc == null)
                        return;
                    bool[] progress = checklistBoxes.Select(item => item.Checked).ToArray();
                    try
                    {
                        _repo.SaveDocumentChecklistProgress(AuthenticatedAccountId, selectedDoc.DocumentId, progress);
                        btnVerify.Enabled = progress.Length == DatabaseRepository.ValidatorChecklistItemCount && progress.All(item => item);
                    }
                    catch (InvalidOperationException ex)
                    {
                        checkBox.CheckedChanged -= handler;
                        checkBox.Checked = !checkBox.Checked;
                        checkBox.CheckedChanged += handler;
                        btnVerify.Enabled = checklistBoxes.Count == DatabaseRepository.ValidatorChecklistItemCount && checklistBoxes.All(item => item.Checked);
                        MessageBox.Show(ex.Message, "Checklist", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                };
                checkBox.CheckedChanged += handler;
            }

            lst.SelectedIndexChanged += (s, e) =>
            {
                if (lst.SelectedIndex >= 0 && lst.SelectedIndex < docs.Count)
                    UpdatePreview(docs[lst.SelectedIndex]);
            };
            if (docs.Count > 0)
                lst.SelectedIndex = 0;

            chkCard.Controls.AddRange(new Control[] { btnVerify, btnCorr });
            chkCard.Height = Math.Max(chkCard.Height, btnVerify.Bottom + 16);
            p.Controls.Add(chkCard);

            void LayoutDocumentCards()
            {
                int pageWidth = Math.Max(p.ClientSize.Width, 400);
                int pageHeight = Math.Max(p.ClientSize.Height, 560);
                int margin = 16;
                int gap = 12;
                bool sideBySide = pageWidth >= 1120;
                int availableWidth = Math.Max(280, pageWidth - margin * 2 - (sideBySide ? gap * 2 : 0));

                if (sideBySide)
                {
                    int queueWidth = (int)(availableWidth * 0.34);
                    int previewWidth = (int)(availableWidth * 0.37);
                    int checklistCardWidth = availableWidth - queueWidth - previewWidth;
                    qCard.Bounds = new Rectangle(margin, 0, queueWidth, pageHeight);
                    docCard.Bounds = new Rectangle(qCard.Right + gap, 0, previewWidth, pageHeight);
                    chkCard.Bounds = new Rectangle(docCard.Right + gap, 0, checklistCardWidth, pageHeight);
                    p.AutoScrollMinSize = Size.Empty;
                }
                else
                {
                    int cardWidth = availableWidth;
                    int queueHeight = Math.Max(360, Math.Min(460, pageHeight - 32));
                    int previewHeight = Math.Max(360, Math.Min(460, pageHeight - 32));
                    int checklistHeight = Math.Max(460, Math.Min(560, pageHeight - 32));
                    qCard.Bounds = new Rectangle(margin, 0, cardWidth, queueHeight);
                    docCard.Bounds = new Rectangle(margin, qCard.Bottom + gap, cardWidth, previewHeight);
                    chkCard.Bounds = new Rectangle(margin, docCard.Bottom + gap, cardWidth, checklistHeight);
                    p.AutoScrollMinSize = new Size(0, chkCard.Bottom + margin);
                }

                int queueInnerWidth = Math.Max(120, qCard.ClientSize.Width - 32);
                int queueTop = (qCard.Controls.OfType<Label>().FirstOrDefault(label => Equals(label.Tag, "CardSubtitle"))?.Bottom ?? 58) + 16;
                lst.Location = new Point(16, queueTop);
                lst.Size = new Size(queueInnerWidth, Math.Max(100, qCard.ClientSize.Height - queueTop - 16));

                int cardInnerWidth = Math.Max(120, docCard.ClientSize.Width - 32);
                var cardTitle = docCard.Controls.OfType<Label>().FirstOrDefault(label => Equals(label.Tag, "CardTitle"));
                var cardSubtitle = docCard.Controls.OfType<Label>().FirstOrDefault(label => Equals(label.Tag, "CardSubtitle"));
                int actionTop = (cardSubtitle?.Bottom ?? cardTitle?.Bottom ?? 50) + 16;
                actionPanel.Location = new Point(16, actionTop);
                actionPanel.Width = cardInnerWidth;
                int buttonGap = 6;
                int buttonWidth = Math.Max(88, (cardInnerWidth - buttonGap * 3) / 3);
                foreach (Button button in actionPanel.Controls)
                {
                    button.Width = buttonWidth;
                    button.Height = 36;
                    button.Margin = new Padding(0, 0, buttonGap, 4);
                }
                actionPanel.Height = actionPanel.PreferredSize.Height + 4;
                lblPreview.Location = new Point(16, actionPanel.Bottom + 8);
                lblPreview.Size = new Size(cardInnerWidth, Math.Max(100, docCard.ClientSize.Height - lblPreview.Top - 16));

                int checklistWidth = Math.Max(120, chkCard.ClientSize.Width - 32);
                int checklistTop = (chkCard.Controls.OfType<Label>().FirstOrDefault(label => Equals(label.Tag, "CardSubtitle"))?.Bottom ?? 58) + 16;
                foreach (CheckBox checkBox in checklistBoxes)
                {
                    var measured = TextRenderer.MeasureText(checkBox.Text, checkBox.Font,
                        new Size(Math.Max(1, checklistWidth - 28), int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
                    checkBox.Location = new Point(16, checklistTop);
                    checkBox.Size = new Size(checklistWidth, Math.Max(30, measured.Height + 4));
                    checklistTop = checkBox.Bottom + 8;
                }
                txtRemarks.Location = new Point(16, checklistTop + 8);
                txtRemarks.Width = checklistWidth;
                txtRemarks.Height = Math.Min(140, Math.Max(96, chkCard.ClientSize.Height / 4));
                bool stackChecklistButtons = checklistWidth < 360;
                int buttonTop = txtRemarks.Bottom + 12;
                int checklistButtonWidth = stackChecklistButtons ? checklistWidth : (checklistWidth - 16) / 2;
                btnVerify.Location = new Point(16, buttonTop);
                btnVerify.Size = new Size(checklistButtonWidth, 40);
                btnCorr.Location = new Point(16 + (stackChecklistButtons ? 0 : checklistButtonWidth + 16), buttonTop + (stackChecklistButtons ? 48 : 0));
                btnCorr.Size = new Size(checklistButtonWidth, 40);
                chkCard.Height = Math.Max(chkCard.Height, btnCorr.Bottom + 16);
                if (!sideBySide)
                    p.AutoScrollMinSize = new Size(0, chkCard.Bottom + margin);
            }

            p.SizeChanged += (s, e) => LayoutDocumentCards();
            LayoutDocumentCards();
            return p;
        }

        private static Button CreateDocumentActionButton(string text, Point location)
        {
            var button = new Button
            {
                Text = text,
                Location = location,
                Size = new Size(104, 36),
                BackColor = ThemeManager.BrandSoftBg,
                ForeColor = ThemeManager.BrandPrimary,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            button.FlatAppearance.BorderColor = ThemeManager.BorderColor;
            return button;
        }

        private static void OpenDocumentFile(DocumentFile file)
        {
            string extension = Path.GetExtension(file.FileName);
            if (!new[] { ".pdf", ".docx", ".jpg", ".jpeg", ".png" }.Contains(extension, StringComparer.OrdinalIgnoreCase))
                throw new InvalidOperationException("Opening this file type is not supported. You can still download it.");

            string directory = Path.Combine(Path.GetTempPath(), "ScholarshipTracker", "Validator", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string filePath = Path.Combine(directory, Path.GetFileName(file.FileName));
            File.WriteAllBytes(filePath, file.Content);
            Process.Start(new ProcessStartInfo { FileName = filePath, UseShellExecute = true });
        }

        private static void PreviewDocumentFile(DocumentFile file)
        {
            if (file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            {
                using var stream = new MemoryStream(file.Content);
                using var source = Image.FromStream(stream);
                using var image = new Bitmap(source);
                using var preview = new Form
                {
                    Text = $"Preview — {file.FileName}",
                    StartPosition = FormStartPosition.CenterParent,
                    MinimumSize = new Size(480, 360),
                    Size = new Size(900, 700),
                    BackColor = ThemeManager.CardBg
                };
                preview.Controls.Add(new PictureBox
                {
                    Dock = DockStyle.Fill,
                    Image = image,
                    SizeMode = PictureBoxSizeMode.Zoom,
                    BackColor = ThemeManager.CardBg
                });
                preview.ShowDialog();
                return;
            }

            if (file.ContentType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase))
            {
                OpenDocumentFile(file);
                return;
            }

            throw new InvalidOperationException("Built-in preview is available for images and PDF files. Use Open or Download for this file type.");
        }

        private static Label CreateValidatorWrappedLabel(string text, Font font, Color color, int maxWidth, Point location)
        {
            return new Label
            {
                Text = text,
                ForeColor = color,
                Font = font,
                AutoSize = true,
                MaximumSize = new Size(maxWidth, 0),
                Location = location
            };
        }

        private Control BuildApplicantInformationView()
        {
            var page = new Panel { AutoScroll = true };
            var documents = _repo.GetAllDocumentsForValidator(AuthenticatedAccountId);
            var applicants = documents.Where(document => document.ApplicantId > 0)
                .GroupBy(document => document.ApplicantId)
                .Select(group => new
                {
                    ApplicantId = group.Key,
                    Applicant = group.First().Applicant,
                    SubmittedDocuments = group.Count(),
                    VerifiedDocuments = group.Count(document => document.Status.Equals("Verified", StringComparison.OrdinalIgnoreCase) ||
                        document.Status.Equals("Validated", StringComparison.OrdinalIgnoreCase) || document.Status.Equals("Reviewed", StringComparison.OrdinalIgnoreCase))
                }).ToList();
            var listCard = CreateCard(0, 0, 520, 560, "Applicants with submitted records", "Read-only Applicant information");
            var grid = new DataGridView
            {
                Location = new Point(16, 62), Size = new Size(488, 480), ReadOnly = true,
                AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                DataSource = applicants
            };
            ConfigureGridColumns(grid, ("ApplicantId", "Applicant ID"), ("Applicant", "Applicant"),
                ("SubmittedDocuments", "Documents"), ("VerifiedDocuments", "Verified"));
            listCard.Controls.Add(grid);
            page.Controls.Add(listCard);

            var detailsCard = CreateCard(536, 0, 600, 560, "Applicant information", "Select an Applicant record");
            detailsCard.AutoScroll = true;
            var details = new TextBox
            {
                Location = new Point(16, 62), Size = new Size(568, 480), Multiline = true, ReadOnly = true,
                WordWrap = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 9.5f), BackColor = ThemeManager.CardBg, ForeColor = ThemeManager.TextPrimary,
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };
            detailsCard.Controls.Add(details);
            page.Controls.Add(detailsCard);

            void ShowApplicant(int applicantId)
            {
                var profile = _repo.GetApplicantProfileForStaff(AuthenticatedAccountId, PortalRole.Validator, applicantId);
                var submitted = documents.Where(document => document.ApplicantId == applicantId).ToList();
                string documentLines = submitted.Count == 0 ? "No submitted documents." : string.Join(Environment.NewLine,
                    submitted.Select(document => $"• {document.DocType} — {document.Status}; submitted {document.Uploaded}" +
                        (string.IsNullOrWhiteSpace(document.Feedback) ? string.Empty : $"; Validator feedback: {document.Feedback}")));
                detailsCard.Controls.OfType<Label>().First(label => Equals(label.Tag, "CardSubtitle")).Text = $"{profile.Name} · Applicant #{profile.Id}";
                details.Text = $@"READ-ONLY APPLICANT RECORD
Name: {profile.Name}
Applicant ID: {profile.Id}
Age: {profile.Age}
Contact: {profile.Contact}
Program: {profile.Program}
GPA: {profile.Gpa:F2} (1.00 is best; lower is better)
School: {profile.School}
Family background: {profile.FamilyBg}

SUBMITTED RECORDS
{documentLines}";
            }

            grid.SelectionChanged += (s, e) =>
            {
                if (grid.CurrentRow?.DataBoundItem is not null)
                {
                    try
                    {
                        ShowApplicant(Convert.ToInt32(grid.CurrentRow.Cells["ApplicantId"].Value));
                    }
                    catch (InvalidOperationException ex)
                    {
                        details.Text = ex.Message;
                    }
                }
            };
            if (grid.Rows.Count > 0)
            {
                grid.Rows[0].Selected = true;
                if (grid.Columns.Contains("ApplicantId"))
                    ShowApplicant(Convert.ToInt32(grid.Rows[0].Cells["ApplicantId"].Value));
            }
            ConfigureResponsiveTablePage(page, listCard, grid, detailsCard);
            return page;
        }

        private Control BuildReportAdminView()
        {
            var page = new Panel { AutoScroll = true };
            var documents = _repo.GetAllDocumentsForValidator(AuthenticatedAccountId);
            var applicantChoices = documents.Where(document => document.ApplicantId > 0)
                .GroupBy(document => document.ApplicantId)
                .Select(group => (Id: group.Key, Name: group.First().Applicant))
                .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToList();
            var card = CreateCard(0, 0, 760, 720, "Report suspected integrity concern", "A report is an allegation for Admin review, not proof or an automatic account action");
            card.AutoScroll = true;
            int y = 90;
            Label AddFieldLabel(string text, int top)
            {
                var label = new Label { Text = text, AutoSize = true, ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Location = new Point(16, top) };
                card.Controls.Add(label);
                return label;
            }
            AddFieldLabel("Applicant", y);
            var applicantSelect = new ComboBox { Location = new Point(16, y + 22), Size = new Size(680, 30), DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 9.5f) };
            foreach (var choice in applicantChoices)
                applicantSelect.Items.Add($"{choice.Name} (#{choice.Id})");
            card.Controls.Add(applicantSelect);
            if (applicantChoices.Count > 0) applicantSelect.SelectedIndex = 0;
            y += 68;

            AddFieldLabel("Related document (optional)", y);
            var documentSelect = new ComboBox { Location = new Point(16, y + 22), Size = new Size(680, 30), DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 9.5f) };
            card.Controls.Add(documentSelect);
            y += 68;

            AddFieldLabel("Report reason", y);
            var reasonSelect = new ComboBox { Location = new Point(16, y + 22), Size = new Size(680, 30), DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 9.5f) };
            reasonSelect.Items.AddRange(new object[] { "Dishonest or false Applicant information", "Falsified, altered, or fraudulent document", "Impersonation or another person's credentials", "Use of another person's personal information or records", "Other suspected inconsistency" });
            reasonSelect.SelectedIndex = 0;
            card.Controls.Add(reasonSelect);
            y += 68;

            AddFieldLabel("Detailed explanation", y);
            var details = new TextBox { Location = new Point(16, y + 22), Size = new Size(680, 100), Multiline = true, WordWrap = true, ScrollBars = ScrollBars.Vertical, Font = new Font("Segoe UI", 9f), BackColor = ThemeManager.InputBg, ForeColor = ThemeManager.TextPrimary };
            card.Controls.Add(details);
            y += 132;

            AddFieldLabel("Supporting evidence notes", y);
            var evidenceNotes = new TextBox { Location = new Point(16, y + 22), Size = new Size(680, 84), Multiline = true, WordWrap = true, ScrollBars = ScrollBars.Vertical, Font = new Font("Segoe UI", 9f), BackColor = ThemeManager.InputBg, ForeColor = ThemeManager.TextPrimary };
            card.Controls.Add(evidenceNotes);
            y += 114;
            var evidenceFileLabel = new Label { Text = "No evidence file attached", Location = new Point(16, y + 10), Size = new Size(420, 32), ForeColor = ThemeManager.TextSecondary, Font = new Font("Segoe UI", 8.5f), AutoEllipsis = true };
            var attachEvidence = new Button { Text = "Attach evidence file", Location = new Point(450, y), Size = new Size(246, 36), BackColor = ThemeManager.BrandSoftBg, ForeColor = ThemeManager.BrandPrimary, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), Cursor = Cursors.Hand };
            attachEvidence.FlatAppearance.BorderColor = ThemeManager.BorderColor;
            byte[]? evidenceContent = null;
            string evidenceFileName = string.Empty;
            attachEvidence.Click += (s, e) =>
            {
                using var dialog = new OpenFileDialog { Title = "Attach supporting evidence", CheckFileExists = true, Multiselect = false };
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                var fileInfo = new FileInfo(dialog.FileName);
                if (fileInfo.Length <= 0 || fileInfo.Length > 25 * 1024 * 1024)
                {
                    MessageBox.Show("Evidence files must be between 1 byte and 25 MB.", "Evidence file", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                try
                {
                    evidenceContent = File.ReadAllBytes(dialog.FileName);
                    evidenceFileName = Path.GetFileName(dialog.FileName);
                    evidenceFileLabel.Text = $"{evidenceFileName} ({fileInfo.Length / 1024} KB)";
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    MessageBox.Show(ex.Message, "Evidence file", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            card.Controls.AddRange(new Control[] { evidenceFileLabel, attachEvidence });
            y += 52;

            var submit = new Button { Text = "Submit allegation to Admin", Location = new Point(16, y), Size = new Size(680, 42), BackColor = ThemeManager.BrandPrimary, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Cursor = Cursors.Hand };
            submit.FlatAppearance.BorderSize = 0;
            submit.Click += (s, e) =>
            {
                int index = applicantSelect.SelectedIndex;
                if (index < 0 || index >= applicantChoices.Count)
                {
                    MessageBox.Show("Select an Applicant with submitted records.", "Validator report", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                int applicantId = applicantChoices[index].Id;
                int? documentId = null;
                if (documentSelect.SelectedIndex > 0)
                {
                    string selectedDocumentText = documentSelect.SelectedItem?.ToString() ?? string.Empty;
                    string documentIdText = selectedDocumentText.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.TrimStart('#') ?? string.Empty;
                    if (int.TryParse(documentIdText, out int selectedDocumentId) &&
                        documents.Any(document => document.ApplicantId == applicantId && document.DocumentId == selectedDocumentId))
                        documentId = selectedDocumentId;
                }
                try
                {
                    int reportId = _repo.SubmitValidatorReport(AuthenticatedAccountId, applicantId, documentId,
                        reasonSelect.Text, details.Text, evidenceNotes.Text, evidenceFileName, evidenceContent);
                    MessageBox.Show($"Report #{reportId} was saved for Admin review. The report is an allegation and does not automatically suspend or delete an account.", "Validator report", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    details.Clear();
                    evidenceNotes.Clear();
                    evidenceContent = null;
                    evidenceFileName = string.Empty;
                    evidenceFileLabel.Text = "No evidence file attached";
                }
                catch (InvalidOperationException ex)
                {
                    MessageBox.Show(ex.Message, "Validator report", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            card.Controls.Add(submit);

            void RefreshDocumentChoices()
            {
                documentSelect.Items.Clear();
                documentSelect.Items.Add("No specific document");
                if (applicantSelect.SelectedIndex >= 0 && applicantSelect.SelectedIndex < applicantChoices.Count)
                {
                    int id = applicantChoices[applicantSelect.SelectedIndex].Id;
                    foreach (var document in documents.Where(item => item.ApplicantId == id))
                        documentSelect.Items.Add($"#{document.DocumentId} {document.DocType} — {document.Status}");
                }
                documentSelect.SelectedIndex = 0;
            }
            applicantSelect.SelectedIndexChanged += (s, e) => RefreshDocumentChoices();
            RefreshDocumentChoices();
            page.Controls.Add(card);
            card.Width = Math.Max(400, page.ClientSize.Width - 16);
            page.SizeChanged += (s, e) => card.Width = Math.Max(400, page.ClientSize.Width - 16);
            card.AutoScrollMinSize = new Size(0, submit.Bottom + 20);
            return page;
        }

        private Control BuildNotificationsView()
        {
            var items = _repo.GetNotifications(PortalRole.Validator, AuthenticatedAccountId);
            return CreateRoleNotificationsView(
                items,
                () => _repo.GetNotifications(PortalRole.Validator, AuthenticatedAccountId),
                id => _repo.MarkNotificationRead(id, PortalRole.Validator, AuthenticatedAccountId),
                () => _repo.MarkAllNotificationsRead(PortalRole.Validator, AuthenticatedAccountId));
        }
    }
}
