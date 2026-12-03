USE ScholarshipTrackerDB;
GO

SET XACT_ABORT ON;
BEGIN TRANSACTION;

CREATE TABLE #ScholarshipSeed
(
	title nvarchar(200) NOT NULL,
	description nvarchar(1000) NOT NULL,
	eligibility nvarchar(1000) NOT NULL,
	requirements nvarchar(1000) NOT NULL,
	deadline date NOT NULL,
	scholarship_status varchar(20) NOT NULL,
	sponsor nvarchar(100) NOT NULL,
	location nvarchar(200) NOT NULL,
	benefit nvarchar(1000) NOT NULL
);

INSERT INTO #ScholarshipSeed
	(title, description, eligibility, requirements, deadline, scholarship_status, sponsor, location, benefit)
VALUES
	(N'CHED Merit Scholarship Program', N'financial assistance for incoming first-year college students', N'GPA > 1.50', N'TOR, Certificate of Enrollment, Valid ID', '2026-11-15', 'Open', N'Government', N'Nationwide', N'Financial assistance for incoming first-year college students'),
	(N'CHED Tulong Dunong Program', N'financial assistance program', N'GPA > 2.00', N'TOR, Birth Certificate, Valid ID', '2026-11-20', 'Open', N'Government', N'Nationwide', N'Financial assistance program'),
	(N'SM College Scholarship Program', N'Provides full tuition', N'GPA > 2.00', N'Birth Certificate, TOR, Valid ID', '2026-11-30', 'Open', N'SM', N'Nationwide', N'Provides full tuition'),
	(N'OWWA Education for Development Scholarship Program', N'Grants financial support to qualified dependents of active Overseas Filipino Workers', N'GPA > 2.25', N'TOR, Enrollment Certificate', '2026-12-05', 'Open', N'OWWA', N'Nationwide', N'Financial support for dependents of active OFWs'),
	(N'Ayala Foundation Scholarship', N'Offers financial and educational support for qualified student', N'GPA > 1.50', N'TOR, Good Moral, Valid ID', '2026-12-10', 'Open', N'Ayala', N'Nationwide', N'Financial and educational support'),
	(N'DOST-SEI Science and Technology', N'Provided by the Department of Science and Technology for students pursuing priority STEM courses', N'GPA > 1.75', N'TOR, Stem Courses, Good Moral, Valid ID', '2026-12-15', 'Open', N'Government', N'Nationwide', N'STEM priority scholarship grant'),
	(N'Dr. Pio Valenzuela Scholarship Program', N'Helps qualified college students from Valenzuela City through financial assistance', N'GPA > 2.00', N'TOR, Good Moral, Valid ID', '2026-04-20', 'Close', N'Government', N'Valenzuela City', N'Local college financial assistance'),
	(N'MegaWorld Foundation', N'Covers full tuition and a monthly allowance', N'GPA > 2.00', N'TOR, Family Income Proof, Valid ID', '2027-01-10', 'Open', N'MegaWorld Corporation', N'Nationwide', N'Full tuition and monthly allowance'),
	(N'Aboitiz Foundation', N'Receive full tuition and a monthly allowance and also get stipends while studying for board exams', N'GPA > 1.50', N'TOR, Birth Certificate, Valid ID', '2027-01-15', 'Open', N'Aboitiz', N'Nationwide', N'Full tuition and a monthly allowance'),
	(N'Universal Access to Quality Tertiary Education Act (Free Tuition Law)', N'Provides free tuition and miscellaneous fees for eligible undergraduate students', N'GPA > 1.75', N'Good Moral, TOR, Enrollment Certificate', '2027-01-20', 'Open', N'Government', N'Nationwide', N'Free tuition and miscellaneous fees'),
	(N'Landbank Gawad Patnubay Scholarship', N'Provides financial assistance to deserving college students', N'GPA > 1.75', N'TOR, Valid ID, Certificate of Enrollment', '2027-01-25', 'Open', N'Landbank', N'Nationwide', N'Financial assistance to deserving college students'),
	(N'Metrobank Foundation Scholarship', N'Supports academically talented students through educational assistance', N'GPA > 1.50', N'TOR, Good Moral, Valid ID', '2027-02-01', 'Open', N'Metrobank Foundation', N'Nationwide', N'Educational assistance for academically talented students'),
	(N'Jollibee Group Foundation Scholarship', N'Provides educational support to qualified students in need', N'GPA > 2.00', N'TOR, Birth Certificate, Income Certificate', '2027-02-05', 'Open', N'Jollibee Group Foundation', N'Nationwide', N'Educational support for qualified students in need'),
	(N'BPI Foundation Scholarship', N'Offers financial assistance to deserving college students', N'GPA > 1.75', N'TOR, Enrollment Certificate, Valid ID', '2027-02-10', 'Open', N'BPI Foundation', N'Nationwide', N'Financial assistance to deserving college students'),
	(N'PLDT-Smart Foundation Scholarship', N'Supports students pursuing higher education through financial aid', N'GPA > 1.75', N'TOR, Good Moral, Proof of Income', '2027-02-15', 'Open', N'PLDT-Smart Foundation', N'Nationwide', N'Financial aid for students pursuing higher education'),
	(N'Security Bank Foundation Scholarship', N'Provides educational opportunities for qualified Filipino students', N'GPA > 2.00', N'TOR, Valid ID, Certificate of Enrollment', '2027-02-20', 'Open', N'Security Bank Foundation', N'Nationwide', N'Educational opportunities for qualified Filipino students'),
	(N'Megaworld Foundation Scholarship Program', N'Provides tuition assistance and allowances to qualified scholars', N'GPA > 2.00', N'TOR, Income Certificate, Good Moral', '2027-02-25', 'Open', N'Megaworld Foundation', N'Nationwide', N'Tuition assistance and allowances'),
	(N'Philippine Airlines Foundation Scholarship', N'Provides educational support for eligible college students', N'GPA > 1.75', N'TOR, Birth Certificate, Valid ID', '2027-03-01', 'Open', N'Philippine Airlines Foundation', N'Nationwide', N'Educational support for eligible college students'),
	(N'Cebuana Lhuillier Foundation Scholarship', N'Helps deserving students pursue their college education', N'GPA > 2.00', N'TOR, Enrollment Certificate, Proof of Income', '2027-03-05', 'Open', N'Cebuana Lhuillier Foundation', N'Nationwide', N'Financial support for deserving students'),
	(N'Robinsons Foundation Scholarship', N'Provides financial support for qualified students pursuing higher education', N'GPA > 1.75', N'TOR, Good Moral, Valid ID', '2027-03-10', 'Open', N'Robinsons Foundation', N'Nationwide', N'Financial support for qualified students');

IF COL_LENGTH(N'dbo.Scholarship', N'title') IS NOT NULL
BEGIN
	INSERT INTO dbo.Scholarship (title, provider, location, benefit, eligibility, deadline, status, description)
	SELECT s.title, s.sponsor, s.location, s.benefit, s.eligibility, s.deadline, s.scholarship_status, s.description
	FROM #ScholarshipSeed AS s
	WHERE NOT EXISTS
	(
		SELECT 1 FROM dbo.Scholarship AS existing
		WHERE LOWER(LTRIM(RTRIM(existing.title))) = LOWER(LTRIM(RTRIM(s.title)))
	);
END
ELSE
BEGIN
	INSERT INTO dbo.Scholarship (scholarship_name, s_description, eligibility, requirements, deadline, scholarship_status, sponsor)
	SELECT s.title, s.description, s.eligibility, s.requirements, s.deadline, s.scholarship_status, s.sponsor
	FROM #ScholarshipSeed AS s
	WHERE NOT EXISTS
	(
		SELECT 1 FROM dbo.Scholarship AS existing
		WHERE LOWER(LTRIM(RTRIM(existing.scholarship_name))) = LOWER(LTRIM(RTRIM(s.title)))
	);
END;

COMMIT TRANSACTION;
