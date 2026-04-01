using Astra.Mvc.ViewModels.Common;
using Astra.Mvc.ViewModels.Mahasiswa;
using Astra.Mvc.ViewModels.Public;
using Astra.Mvc.ViewModels.Staff;
using Astra.Mvc.ViewModels.Wadek;

namespace Astra.Mvc.Data;

public static class AstraDemoData
{
    public static LandingPageViewModel GetLandingPage() => new()
    {
        Description = "ASTRA adalah sistem peminjaman ruangan yang dirancang untuk memudahkan mahasiswa dan pihak akademik dalam mengelola proses peminjaman secara cepat, tertata, dan transparan.",
        Features =
        [
            new() { Icon = "D", Title = "Deteksi bentrok", Description = "Cek tumpang tindih ruang, tanggal, dan jam secara otomatis." },
            new() { Icon = "R", Title = "Rekomendasi SAW", Description = "Sistem memberi saran ruang terbaik dari kapasitas dan fasilitas." },
            new() { Icon = "A", Title = "Approval bertingkat", Description = "Status Diajukan - Diproses - Diverifikasi - Disetujui / Tolak." }
        ],
        Stats =
        [
            new() { Title = "Ruang aktif hari ini", Value = "18", Subtitle = "7 ruang paling ramai", Tone = "green" },
            new() { Title = "Pengajuan bulan ini", Value = "126", Subtitle = "24 butuh verifikasi", Tone = "orange" }
        ],
        Login = new LoginViewModel { Role = "Mahasiswa" }
    };

    public static StudentDashboardViewModel GetStudentDashboard() => new()
    {
        HeroTitle = "Cari ruang yang pas untuk kegiatanmu.",
        HeroSubtitle = "Mulai dari filter waktu, kapasitas, fasilitas, hingga rekomendasi ruang berbasis skor kecocokan.",
        Stats =
        [
            new() { Title = "Pengajuan aktif", Value = "03", Subtitle = "1 butuh revisi dokumen", Tone = "orange" },
            new() { Title = "Ruang tersedia", Value = "18", Subtitle = "Untuk rentang 08:00 - 16:00", Tone = "green" },
            new() { Title = "Notifikasi baru", Value = "05", Subtitle = "2 keputusan sudah keluar", Tone = "blue" },
            new() { Title = "Draft tersimpan", Value = "02", Subtitle = "Lanjutkan kapan saja", Tone = "purple" }
        ],
        RecommendedRooms =
        [
            new() { Name = "Ruang Seminar A", Location = "Gedung FST Lt. 2", Features = "80 kursi • Proyektor • AC", MatchScore = 89 },
            new() { Name = "Lab Komputasi 2", Location = "Gedung FST Lt. 3", Features = "40 PC • LCD • Wi-Fi", MatchScore = 92 },
            new() { Name = "Kelas FST 3.05", Location = "Gedung FST Lt. 3", Features = "32 kursi • Papan • AC", MatchScore = 84 }
        ],
        SubmissionSteps =
        [
            new() { Order = 1, Title = "Diajukan", Status = "Selesai" },
            new() { Order = 2, Title = "Diproses", Status = "Selesai" },
            new() { Order = 3, Title = "Diverifikasi", Status = "Sedang berjalan" },
            new() { Order = 4, Title = "Disetujui", Status = "Menunggu" }
        ],
        QuickRecommendations =
        [
            "Lab Komputasi 2 - 92%",
            "Ruang Seminar A - 89%",
            "Kelas FST 3.05 - 84%",
            "Studio Presentasi - 79%"
        ]
    };

    public static CalendarViewModel GetCalendar() => new()
    {
        MonthLabel = "April 2026",
        RoomType = "Seminar / Kelas / Lab",
        Building = "FST",
        SearchKeyword = "Ruang Seminar A",
        SelectedRoom = "Ruang Seminar A",
        SelectedCapacity = 80,
        SelectedFacilities = "LCD, AC, Audio",
        SelectedLocation = "Gedung FST Lt. 2",
        Rooms =
        [
            new() { Name = "Ruang Seminar A", IsAvailable = true },
            new() { Name = "Lab Komputasi 2", IsAvailable = true },
            new() { Name = "Kelas FST 3.05", IsAvailable = false },
            new() { Name = "Studio Presentasi", IsAvailable = true }
        ],
        Days =
        [
            Day("1", false), Day("2", true), Day("3", true), Day("4", false), Day("5", true), Day("6", false), Day("7", true),
            Day("8", false), Day("9", true), Day("10", false), Day("11", true), Day("12", false), Day("13", true), Day("14", false),
            Day("15", true), Day("16", false), Day("17", true), Day("18", false), Day("19", true), Day("20", false), Day("21", true),
            Day("22", false), Day("23", true), Day("24", false), Day("25", true), Day("26", false), Day("27", true), Day("28", false),
            Day("29", true), Day("30", false), Day("31", true)
        ]
    };

    public static SubmissionViewModel GetSubmission() => new()
    {
        ActivityName = "Seminar MBKM ASTRA",
        Organization = "Program Studi Sistem Informasi",
        EventDate = "17 April 2026",
        StartTime = "09:00",
        EndTime = "12:00",
        Participants = 40,
        Description = "Tuliskan tujuan kegiatan dan kebutuhan ruangan secara singkat.",
        ActivityType = "Seminar / Workshop / Rapat",
        RequiredFacilities = "Proyektor, sound system, AC",
        Recommendations =
        [
            new() { Name = "Lab Komputasi 2", Location = "Skor kecocokan", Features = "PC, LCD, Wi-Fi", MatchScore = 92 },
            new() { Name = "Ruang Seminar A", Location = "Skor kecocokan", Features = "Audio, LCD, AC", MatchScore = 89 },
            new() { Name = "Kelas FST 3.05", Location = "Skor kecocokan", Features = "Papan, AC", MatchScore = 84 }
        ],
        Attachments =
        [
            "Surat permohonan.pdf",
            "Proposal kegiatan.pdf",
            "Tanda tangan peminjam.pdf"
        ],
        SubmissionSteps =
        [
            new() { Order = 1, Title = "Diajukan", Status = "Sedang berjalan" },
            new() { Order = 2, Title = "Diproses", Status = "Menunggu" },
            new() { Order = 3, Title = "Diverifikasi", Status = "Menunggu" },
            new() { Order = 4, Title = "Disetujui", Status = "Menunggu" }
        ]
    };

    public static HistoryViewModel GetHistory() => new()
    {
        Stats =
        [
            new() { Title = "Total pengajuan", Value = "26", Subtitle = "Sejak semester ini", Tone = "default" },
            new() { Title = "Disetujui", Value = "18", Subtitle = "Tingkat berhasil 69%", Tone = "green" },
            new() { Title = "Butuh revisi", Value = "04", Subtitle = "Lengkapi dokumen", Tone = "yellow" },
            new() { Title = "Ditolak", Value = "04", Subtitle = "Mayoritas karena bentrok", Tone = "red" }
        ],
        Items =
        [
            new() { Activity = "Seminar MBKM ASTRA", Date = "17 Apr 2026", Room = "Lab Komputasi 2", Status = "Disetujui", Actor = "WD3", Note = "Pengajuan selesai dan ruang telah diamankan.", Attachments = ["Surat permohonan.pdf", "Proposal.pdf"] },
            new() { Activity = "Rapat HIMA SI", Date = "10 Apr 2026", Room = "Ruang Seminar A", Status = "Diproses", Actor = "Staff", Note = "Menunggu review pimpinan.", Attachments = ["Surat permohonan.pdf"] },
            new() { Activity = "Workshop UI/UX", Date = "04 Apr 2026", Room = "Aula Mini FST", Status = "Butuh revisi", Actor = "Staff", Note = "Proposal perlu dilengkapi tanda tangan pembina dan revisi rundown.", Attachments = ["Surat permohonan.pdf", "Proposal.pdf", "TandaTangan.pdf"] },
            new() { Activity = "Diskusi PKM", Date = "29 Mar 2026", Room = "Kelas FST 3.05", Status = "Ditolak", Actor = "WD3", Note = "Bentrok jadwal dengan agenda fakultas.", Attachments = ["Proposal.pdf"] },
            new() { Activity = "Mentoring Divisi", Date = "25 Mar 2026", Room = "Studio Presentasi", Status = "Draft", Actor = "You", Note = "Draft belum diajukan.", Attachments = [] }
        ],
        SelectedItem = new HistoryItemViewModel
        {
            Activity = "Workshop UI/UX",
            Date = "04 Apr 2026",
            Room = "Aula Mini FST",
            Status = "Butuh revisi",
            Actor = "Staff",
            Note = "Proposal perlu dilengkapi tanda tangan pembina dan revisi rundown.",
            Attachments = ["Surat permohonan PDF", "Proposal PDF", "Tanda Tangan PDF"]
        }
    };

    public static ProfileViewModel GetStudentProfile() => new()
    {
        FullName = "Mahasiswa",
        Username = "mahasiswa_si",
        Email = "astra@gmail.com",
        PhoneNumber = "000000000000"
    };

    public static ProfileViewModel GetWadekProfile() => new()
    {
        FullName = "Wakil Dekan 3",
        Username = "wadek3_fst",
        Email = "wadek3@kampus.ac.id",
        PhoneNumber = "081200000003"
    };

    public static ProfileViewModel GetKabagProfile() => new()
    {
        FullName = "Kepala Bagian",
        Username = "kabag_fst",
        Email = "kabag@kampus.ac.id",
        PhoneNumber = "081200000004"
    };

    public static StaffDashboardViewModel GetStaffDashboard() => new()
    {
        Stats =
        [
            new() { Title = "Menunggu verifikasi", Value = "12", Subtitle = "Naik 3 dari kemarin", Tone = "orange" },
            new() { Title = "Ruang aktif", Value = "18", Subtitle = "2 ruang maintenance", Tone = "green" },
            new() { Title = "Notifikasi sistem", Value = "07", Subtitle = "2 bentrok baru", Tone = "blue" },
            new() { Title = "Siap diteruskan", Value = "09", Subtitle = "Untuk review pimpinan", Tone = "purple" }
        ],
        QueueItems =
        [
            new() { Applicant = "Siti Qomariah", Activity = "Seminar MBKM ASTRA", Room = "Lab Komputasi 2", Status = "Lengkap", TimeRange = "08:10 - 14:30", Date = "08/01/25 21:23" },
            new() { Applicant = "Miranda P.", Activity = "Workshop UI/UX", Room = "Aula Mini FST", Status = "Cek ulang", TimeRange = "08:32 - 15:00", Date = "09/01/25 08:49" },
            new() { Applicant = "Febri A.", Activity = "Rapat Divisi", Room = "Kelas FST 3.05", Status = "Baru", TimeRange = "09:05 - 16:00", Date = "10/01/25 20:08" },
            new() { Applicant = "HIMA SI", Activity = "Pelatihan PKM", Room = "Ruang Seminar A", Status = "Lengkap", TimeRange = "09:46 - 17:00", Date = "10/01/25 19:27" },
            new() { Applicant = "BEM FST", Activity = "Open House", Room = "Aula Mini FST", Status = "Kurang", TimeRange = "10:11 - 16:30", Date = "11/01/25 22:09" }
        ],
        ApprovedAgenda = ["Seminar MBKM ASTRA 13:00", "Kelas tamu Data Mining 15:00", "Rapat akreditasi 16:00", "Workshop GIS 18:30"],
        Shortcuts = ["Verifikasi dokumen 12", "Kelola data ruang 18", "Cek ruang disetujui 9", "Lihat notifikasi 7"]
    };

    public static VerificationViewModel GetVerification() => new()
    {
        Applicant = "Siti Qomariah",
        Activity = "Seminar MBKM ASTRA",
        Room = "Lab Komputasi 2",
        EventDate = "17 April 2026",
        TimeRange = "09:00 - 12:00",
        Participants = 40,
        Checks =
        [
            new() { Title = "Identitas pemohon valid", Status = "OK" },
            new() { Title = "Proposal terunggah", Status = "OK" },
            new() { Title = "Surat permohonan bertanda tangan", Status = "OK" },
            new() { Title = "Jumlah peserta sesuai ruang", Status = "Cek" },
            new() { Title = "Tidak bentrok jadwal", Status = "OK" }
        ],
        Documents = ["Surat permohonan.pdf", "Proposal kegiatan.pdf", "Tanda tangan peminjam.pdf"],
        AuditTrail =
        [
            new() { Activity = "Pengajuan dibuat", Time = "08:10" },
            new() { Activity = "Dokumen diunggah", Time = "08:12" },
            new() { Activity = "Bentrok dicek", Time = "08:13" },
            new() { Activity = "Masuk antrean", Time = "08:15" },
            new() { Activity = "Dibuka staff", Time = "08:42" }
        ]
    };

    public static RoomManagementViewModel GetRoomManagement() => new()
    {
        Stats =
        [
            new() { Title = "Total ruang", Value = "24", Subtitle = "FST aktif semester ini", Tone = "default" },
            new() { Title = "Siap pakai", Value = "20", Subtitle = "4 perlu perhatian", Tone = "green" },
            new() { Title = "Maintenance", Value = "02", Subtitle = "Cek mingguan", Tone = "yellow" },
            new() { Title = "Tidak layak", Value = "02", Subtitle = "Perlu penggantian", Tone = "red" }
        ],
        Rooms =
        [
            Room("Lab Komputasi 2", "FST Lt. 3", 40, "PC, LCD, AC", "Layak", "Lab aktif untuk praktikum harian."),
            Room("Ruang Seminar A", "FST Lt. 2", 80, "Audio, AC", "Layak", "Prioritas untuk seminar dan workshop."),
            Room("Kelas FST 3.05", "FST Lt. 3", 32, "Papan, AC", "Dalam Perbaikan", "Perlu pengecekan proyektor dan kabel."),
            Room("Studio Presentasi", "FST Lt. 1", 24, "TV, AC", "Layak", "Baik untuk presentasi skala kecil."),
            Room("Aula Mini FST", "FST Lt. 1", 120, "Stage, Audio", "Tidak Layak", "Perlu peremajaan sound system.")
        ],
        SelectedRoom = Room("Lab Komputasi 2", "Gedung FST Lt. 3", 40, "40 PC, LCD, Wi-Fi, AC, Sound", "Status aktif", "Tulis catatan kelayakan, larangan, atau kebutuhan maintenance.")
    };

    public static WadekDashboardViewModel GetWadekDashboard() => new()
    {
        Stats =
        [
            new() { Title = "Menunggu keputusan", Value = "09", Subtitle = "5 prioritas tinggi", Tone = "orange" },
            new() { Title = "Disetujui hari ini", Value = "12", Subtitle = "Sebagian besar kegiatan akademik", Tone = "green" },
            new() { Title = "Ditolak hari ini", Value = "02", Subtitle = "Mayoritas bentrok jadwal", Tone = "red" },
            new() { Title = "Ruang tersibuk", Value = "Seminar A", Subtitle = "Dipakai 32 kali", Tone = "blue" }
        ],
        QueueItems =
        [
            new() { Applicant = "Siti Qomariah", Activity = "Seminar MBKM ASTRA", Room = "Lab Komputasi 2", Status = "Lengkap", Time = "08:10", Priority = "Tinggi" },
            new() { Applicant = "Miranda P.", Activity = "Workshop UI/UX", Room = "Aula Mini FST", Status = "Cek ulang", Time = "08:32", Priority = "Tinggi" },
            new() { Applicant = "Febri A.", Activity = "Rapat Divisi", Room = "Kelas FST 3.05", Status = "Baru", Time = "09:05", Priority = "Sedang" },
            new() { Applicant = "HIMA SI", Activity = "Pelatihan PKM", Room = "Ruang Seminar A", Status = "Lengkap", Time = "09:46", Priority = "Rendah" },
            new() { Applicant = "BEM FST", Activity = "Open house", Room = "Aula Mini FST", Status = "Kurang", Time = "10:11", Priority = "Sedang" }
        ]
    };

    public static ApprovalViewModel GetApproval() => new()
    {
        Activity = "Seminar MBKM ASTRA",
        Applicant = "Siti Qomariah",
        Unit = "Sistem Informasi",
        EventDate = "17 April 2026",
        TimeRange = "09:00 - 12:00",
        ProposedRoom = "Lab Komputasi 2",
        MatchScore = 92,
        Conflicts = 0,
        DocumentStatus = "Lengkap",
        Considerations =
        [
            new() { Label = "Kegiatan akademik resmi", Value = "Ya" },
            new() { Label = "Kapasitas sesuai kebutuhan", Value = "Ya" },
            new() { Label = "Fasilitas sesuai proposal", Value = "Ya" },
            new() { Label = "Alternatif ruang tersedia", Value = "2" }
        ],
        Steps =
        [
            new() { Order = 1, Title = "Diajukan", Status = "Selesai" },
            new() { Order = 2, Title = "Diproses", Status = "Selesai" },
            new() { Order = 3, Title = "Diverifikasi", Status = "Selesai" },
            new() { Order = 4, Title = "Disetujui", Status = "Sedang berjalan" }
        ]
    };

    public static ReportViewModel GetReports() => new()
    {
        Stats =
        [
            new() { Title = "Total pengajuan", Value = "126", Subtitle = "Semester genap 2026", Tone = "default" },
            new() { Title = "Approval rate", Value = "78%", Subtitle = "Naik 6% dari bulan lalu", Tone = "green" },
            new() { Title = "Bentrok jadwal", Value = "14", Subtitle = "Turun 8 kasus", Tone = "yellow" },
            new() { Title = "Ruang tersibuk", Value = "Seminar A", Subtitle = "Dipakai 32 kali", Tone = "blue" }
        ],
        MonthlyUsage =
        [
            new() { Label = "Jan", Value = 91 },
            new() { Label = "Feb", Value = 84 },
            new() { Label = "Mar", Value = 72 },
            new() { Label = "Apr", Value = 66 },
            new() { Label = "Mei", Value = 58 },
            new() { Label = "Jun", Value = 48 }
        ],
        Rejections =
        [
            new() { Label = "Bentrok", Value = 12 },
            new() { Label = "Dokumen", Value = 8 },
            new() { Label = "Kapasitas", Value = 5 },
            new() { Label = "Lainnya", Value = 3 }
        ],
        HeatmapRows =
        [
            new() { Label = "08", Cells = [1, 2, 3, 2, 4] },
            new() { Label = "10", Cells = [2, 4, 5, 4, 3] },
            new() { Label = "12", Cells = [1, 3, 4, 5, 2] },
            new() { Label = "14", Cells = [1, 2, 4, 3, 2] },
            new() { Label = "16", Cells = [1, 2, 2, 3, 1] }
        ],
        TopRooms =
        [
            "Ruang Seminar A - 32x",
            "Lab Komputasi 2 - 28x",
            "Aula Mini FST - 19x",
            "Studio Presentasi - 16x",
            "Kelas FST 3.05 - 14x"
        ],
        Insights =
        [
            new() { Title = "Puncak pemakaian terjadi awal semester", Tone = "info" },
            new() { Title = "Mayoritas penolakan karena bentrok jadwal", Tone = "info" },
            new() { Title = "Ruang seminar paling dibutuhkan kegiatan himpunan", Tone = "info" },
            new() { Title = "Perlu peremajaan Aula Mini FST", Tone = "action" }
        ]
    };

    private static CalendarDayViewModel Day(string dayLabel, bool available) => new()
    {
        DayLabel = dayLabel,
        IsAvailable = available,
        StatusLabel = available ? "Tersedia" : "Tidak tersedia"
    };

    private static RoomInventoryItemViewModel Room(string name, string location, int capacity, string features, string status, string notes) => new()
    {
        Name = name,
        Location = location,
        Capacity = capacity,
        Features = features,
        Status = status,
        Notes = notes
    };
}