import tkinter as tk
from tkinter import ttk, messagebox

class ScholarshipTrackerApp(tk.Tk):
    def __init__(self):
        super().__init__()
        self.title("Scholarship Tracker — Quick Launcher")
        self.geometry("980x620")
        self.configure(bg="#F8FAFC")

        self.role = tk.StringVar(value="Applicant")
        self.scholarships = [
            ("DOST-SEI Undergraduate Scholarship", "MERIT-BASED", "Ongoing", "Nov 12, 2026", "Full tuition + monthly stipend"),
            ("SM Foundation College Scholarship", "FOUNDATION", "Ongoing", "Nov 30, 2026", "Tuition + allowance (4 yrs)"),
            ("Ayala Merit Scholars Award", "COMMUNITY", "Ongoing", "Dec 15, 2026", "P100,000 / year"),
            ("Women in Engineering Grant", "MERIT-BASED", "Opening Soon", "Jan 20, 2027", "P60,000 grant + mentorship"),
        ]

        self._build_ui()

    def _build_ui(self):
        sidebar = tk.Frame(self, bg="#FFFFFF", width=220, highlightbackground="#E2E8F0", highlightthickness=1)
        sidebar.pack(side="left", fill="y")

        tk.Label(sidebar, text="ScholarTrack", bg="#FFFFFF", fg="#1D4ED8", font=("Segoe UI", 14, "bold")).pack(anchor="w", padx=18, pady=(18, 2))
        tk.Label(sidebar, text="Instant Desktop Prototype", bg="#FFFFFF", fg="#64748B", font=("Segoe UI", 9)).pack(anchor="w", padx=18, pady=(0, 14))

        tk.Label(sidebar, text="ACTIVE PORTAL", bg="#FFFFFF", fg="#94A3B8", font=("Segoe UI", 8, "bold")).pack(anchor="w", padx=18, pady=(6, 4))
        for r in ["Applicant", "Moderator", "Validator", "Admin"]:
            tk.Radiobutton(
                sidebar, text=r, variable=self.role, value=r,
                bg="#FFFFFF", fg="#0F172A", selectcolor="#DBEAFE",
                font=("Segoe UI", 10), command=self._refresh_table
            ).pack(anchor="w", padx=18, pady=3)

        self.main = tk.Frame(self, bg="#F8FAFC")
        self.main.pack(side="right", fill="both", expand=True, padx=20, pady=20)

        top = tk.Frame(self.main, bg="#F8FAFC")
        top.pack(fill="x", pady=(0, 14))

        self.header_lbl = tk.Label(top, text="", bg="#F8FAFC", fg="#0F172A", font=("Segoe UI", 16, "bold"))
        self.header_lbl.pack(side="left")

        tk.Button(
            top, text="+ Add Scholarship", bg="#1D4ED8", fg="#FFFFFF",
            font=("Segoe UI", 9, "bold"), relief="flat", padx=12, pady=6,
            command=self._add_demo_item
        ).pack(side="right")

        cols = ("Title", "Category", "Status", "Deadline", "Benefit")
        self.tree = ttk.Treeview(self.main, columns=cols, show="headings", height=18)
        for c in cols:
            self.tree.heading(c, text=c)
            self.tree.column(c, width=170 if c == "Title" else 130)
        self.tree.pack(fill="both", expand=True)

        self._refresh_table()

    def _refresh_table(self):
        self.header_lbl.config(text=f"{self.role.get()} Workspace")
        for row in self.tree.get_children():
            self.tree.delete(row)
        for item in self.scholarships:
            self.tree.insert("", "end", values=item)

    def _add_demo_item(self):
        idx = len(self.scholarships) + 1
        self.scholarships.insert(0, (f"New Grant #{idx}", "MERIT-BASED", "Ongoing", "Jan 15, 2027", "P40,000 grant"))
        self._refresh_table()
        messagebox.showinfo("Added", f"Added New Grant #{idx} to the {self.role.get()} view.")

if __name__ == "__main__":
    ScholarshipTrackerApp().mainloop()
