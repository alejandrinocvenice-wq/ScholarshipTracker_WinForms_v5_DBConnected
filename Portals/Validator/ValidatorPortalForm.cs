using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ScholarshipTracker.WinForms.Shared;

namespace ScholarshipTracker.WinForms.Portals.Validator
{
    public class ValidatorPortalForm : RoleWorkspaceForm
    {
        private readonly DatabaseRepository _repo = new();

        public ValidatorPortalForm(string name, string initials)
            : base("Validator", name, initials) { }

        protected override System.Collections.Generic.IEnumerable<(string Section, string Key, string Label)> GetNavigationItems() => new[]
        {
            ("Workspace", "Dashboard", "Dashboard"),
            ("Workspace", "Documents", "Documents"),
            ("Workspace", "Notifications", "Notifications")
        };

        protected override Control BuildPageContent(string navKey)
        {
            return navKey switch
            {
                "Documents" => BuildDocumentValidationView(),
                "Notifications" => BuildNotificationsView(),
                _ => BuildDashboardView()
            };
        }

        private Control BuildDashboardView()
        {
            var p = new Panel { AutoScroll = true };
            var docs = _repo.GetDocuments();
            int pending = docs.Count(d => d.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase) || d.Status.Equals("Submitted", StringComparison.OrdinalIgnoreCase));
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

            var queue = CreateCard(0, 178, 760, 500, "Validation queue (dbo.Document)", "Documents submitted by applicants");
            var queueGrid = new DataGridView
            {
                Location = new Point(16, 62),
                Size = new Size(728, 420),
                BackgroundColor = ThemeManager.CardBg,
                BorderStyle = BorderStyle.FixedSingle,
                RowHeadersVisible = false,
                ReadOnly = true,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                DataSource = docs
            };
            ConfigureGridColumns(queueGrid,
                ("DocumentId", "ID"),
                ("FileName", "File"),
                ("DocType", "Document type"),
                ("Applicant", "Applicant"),
                ("Uploaded", "Uploaded"),
                ("Status", "Status"));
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
            var docs = _repo.GetDocuments();

            var qCard = CreateCard(0, 0, 420, 700, "Review queue (dbo.Document)", $"{docs.Count} total documents");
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
                var textSize = TextRenderer.MeasureText(
                    lst.Items[e.Index]?.ToString() ?? string.Empty,
                    lst.Font,
                    new Size(lst.ClientSize.Width - 16, int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
                e.ItemHeight = Math.Max(lst.Font.Height + 10, textSize.Height + 10);
            };
            lst.DrawItem += (s, e) =>
            {
                if (e.Index < 0 || e.Index >= lst.Items.Count) return;
                e.DrawBackground();
                TextRenderer.DrawText(
                    e.Graphics,
                    lst.Items[e.Index]?.ToString() ?? string.Empty,
                    lst.Font,
                    new Rectangle(e.Bounds.Left + 8, e.Bounds.Top + 5, e.Bounds.Width - 16, e.Bounds.Height - 10),
                    (e.State & DrawItemState.Selected) == DrawItemState.Selected ? SystemColors.HighlightText : lst.ForeColor,
                    TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
                if (e.Index < lst.Items.Count - 1)
                {
                    using var separatorPen = new Pen(ThemeManager.BorderColor);
                    int separatorY = e.Bounds.Bottom - 1;
                    e.Graphics.DrawLine(separatorPen, e.Bounds.Left + 8, separatorY, e.Bounds.Right - 8, separatorY);
                }
                e.DrawFocusRectangle();
            };

            foreach (var d in docs)
                lst.Items.Add($"#{d.DocumentId} · {d.DocType} — {d.Applicant} ({d.Status})");

            qCard.Controls.Add(lst);
            p.Controls.Add(qCard);

            var docCard = CreateCard(436, 0, 440, 700, "Document Preview", "Select a document from the queue");
            var lblPreview = CreateValidatorWrappedLabel(
                "Select a document on the left to inspect its metadata.",
                new Font("Segoe UI", 9.5f),
                ThemeManager.TextPrimary,
                400,
                new Point(20, 74));
            docCard.Controls.Add(lblPreview);
            p.Controls.Add(docCard);

            DocumentItem? selectedDoc = docs.FirstOrDefault();
            void UpdatePreview(DocumentItem? d)
            {
                if (d == null) return;
                selectedDoc = d;
                docCard.Controls.OfType<Label>().First(l => Equals(l.Tag, "CardTitle")).Text = d.DocType;
                docCard.Controls.OfType<Label>().First(l => Equals(l.Tag, "CardSubtitle")).Text = $"{d.Applicant} · Uploaded {d.Uploaded} · {d.Status}";
                lblPreview.Text = $@"PAMANTASAN NG LUNGSOD NG VALENZUELA
Office of Student Affairs & Scholarships

DOCUMENT RECORD #{d.DocumentId}

Applicant: {d.Applicant} (ID #{d.ApplicantId})
Document Type: {d.DocType}
File Reference: {d.FileName}
Submission Date: {d.Uploaded}
Current Status: {d.Status}

Notes: {d.MetaNote}";
            }

            lst.SelectedIndexChanged += (s, e) =>
            {
                if (lst.SelectedIndex >= 0 && lst.SelectedIndex < docs.Count)
                    UpdatePreview(docs[lst.SelectedIndex]);
            };
            if (docs.Count > 0)
            {
                lst.SelectedIndex = 0;
                UpdatePreview(docs[0]);
            }

            var chkCard = CreateCard(892, 0, 400, 700, "Validation checklist", "Verify or request correction in DB");
            string[] checks =
            {
                "☑ Document is readable and complete",
                "☑ Name matches the applicant record",
                "☑ Issued within the required period",
                "☑ Official stamp or signature present",
                "☑ File format accepted"
            };
            int checklistY = 70;
            foreach (string check in checks)
            {
                var checkLabel = CreateValidatorWrappedLabel(check, new Font("Segoe UI", 9f), ThemeManager.TextPrimary, 368, new Point(16, checklistY));
                chkCard.Controls.Add(checkLabel);
                checklistY = checkLabel.Bottom + 8;
            }

            var txtRemarks = new TextBox
            {
                PlaceholderText = "Add a note for the applicant. Required when requesting a correction.",
                Multiline = true,
                Location = new Point(16, checklistY + 8),
                Size = new Size(368, 140),
                Font = new Font("Segoe UI", 9f),
                BackColor = ThemeManager.InputBg,
                ForeColor = ThemeManager.TextPrimary
            };
            chkCard.Controls.Add(txtRemarks);

            var btnVerify = new Button
            {
                Text = "✓ Mark as verified",
                Location = new Point(16, txtRemarks.Bottom + 16),
                Size = new Size(168, 40),
                BackColor = ThemeManager.BrandPrimary,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold)
            };
            btnVerify.FlatAppearance.BorderSize = 0;
            btnVerify.Click += (s, e) =>
            {
                if (selectedDoc == null) return;
                _repo.UpdateDocumentStatus(selectedDoc.DocumentId, selectedDoc.FileName, "Verified", txtRemarks.Text.Trim());
                MessageBox.Show($"Document #{selectedDoc.DocumentId} ({selectedDoc.DocType}) marked as Verified in SQL Server.", "Validator");
                NavigateTo("Documents");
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
                _repo.UpdateDocumentStatus(selectedDoc.DocumentId, selectedDoc.FileName, "Needs correction", txtRemarks.Text.Trim());
                MessageBox.Show($"Correction requested for Document #{selectedDoc.DocumentId}.", "Validator");
                NavigateTo("Documents");
            };

            chkCard.Controls.AddRange(new Control[] { btnVerify, btnCorr });
            chkCard.Height = Math.Max(chkCard.Height, btnVerify.Bottom + 16);
            p.Controls.Add(chkCard);
            return p;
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

        private Control BuildNotificationsView()
        {
            return CreateRoleNotificationsView(_repo.GetNotifications(PortalRole.Validator));
        }
    }
}
