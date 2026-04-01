
# ASTRA MVC Starter (.NET 8)

Starter project ini dibuat dari referensi layout ASTRA pada PDF/Figma yang berisi:
- Landing + login
- Dashboard Mahasiswa
- Kalender ketersediaan ruang
- Form pengajuan peminjaman
- Riwayat pengajuan
- Profil mahasiswa
- Dashboard Staff Akademik
- Verifikasi dokumen
- Manajemen data ruangan
- Dashboard Wadek 3
- Persetujuan peminjaman
- Laporan statistik
- Monitoring Kepala Bagian

## Cara pakai di Visual Studio 2022 / 2025

1. Buka **Visual Studio**.
2. Pilih **Open a local folder** atau **Open a project / solution**.
3. Buka folder `AstraMvcStarter`.
4. Restore package otomatis.
5. Jalankan dengan profile `https`.
6. Halaman awal ada di `/`.
7. Untuk demo tampilan, pilih peran login:
   - Mahasiswa
   - Staf Akademik
   - Wakil Dekan 3
   - Kepala Bagian

## Urutan folder yang disarankan

```text
AstraMvcStarter
├── Areas
│   ├── Mahasiswa
│   │   ├── Controllers
│   │   └── Views
│   ├── StaffAkademik
│   │   ├── Controllers
│   │   └── Views
│   ├── Wadek3
│   │   ├── Controllers
│   │   └── Views
│   └── Kabag
│       ├── Controllers
│       └── Views
├── Controllers
├── Data
├── Helpers
├── ViewModels
│   ├── Common
│   ├── Public
│   ├── Mahasiswa
│   ├── Staff
│   └── Wadek
├── Views
│   ├── Home
│   └── Shared
└── wwwroot
    └── css
```

## Fungsi tiap folder

### `Areas/`
Karena ASTRA punya banyak peran, folder ini dipakai untuk memisahkan modul per role.
Setiap role punya controller dan view sendiri agar rapi dan mudah dipelihara.

### `Controllers/`
Berisi controller umum. Di project ini:
- `HomeController` untuk landing page dan login demo
- `BaseDashboardController` untuk helper layout/sidebar per role

### `Data/`
Sumber data sementara untuk demo UI.
Nanti bisa diganti dengan:
- Entity Framework Core
- SQL Server
- Repository / Service

### `Helpers/`
Berisi helper yang dipakai berulang, misalnya pembentuk menu sidebar.

### `ViewModels/`
Model khusus tampilan Razor. Pisahkan dari entity database supaya UI lebih fleksibel.

### `Views/Shared/`
Template layout global:
- `_PublicLayout.cshtml` untuk halaman login
- `_DashboardLayout.cshtml` untuk halaman dalam sistem
- partial view seperti kartu statistik, timeline, dan sidebar

### `wwwroot/css/`
Semua styling global.

## Mapping layar Figma/PDF ke MVC

### Public
- `/` -> landing + login

### Mahasiswa
- `/Mahasiswa/Dashboard/Index`
- `/Mahasiswa/Dashboard/Calendar`
- `/Mahasiswa/Dashboard/Submission`
- `/Mahasiswa/Dashboard/History`
- `/Mahasiswa/Dashboard/Profile`

### Staff Akademik
- `/StaffAkademik/Dashboard/Index`
- `/StaffAkademik/Dashboard/Verification`
- `/StaffAkademik/Dashboard/Rooms`

### Wadek 3
- `/Wadek3/Dashboard/Index`
- `/Wadek3/Dashboard/Approval`
- `/Wadek3/Dashboard/Reports`

### Kepala Bagian
- `/Kabag/Dashboard/Index`

## Langkah lanjutan setelah UI selesai

1. Ganti `AstraDemoData` dengan data dari database.
2. Tambahkan `Entity Framework Core`.
3. Tambahkan autentikasi memakai ASP.NET Core Identity.
4. Buat entity:
   - User
   - Room
   - BookingRequest
   - Approval
   - Notification
   - Facility
5. Pisahkan service:
   - `IRoomService`
   - `IBookingService`
   - `IApprovalService`
   - `IReportService`

## Catatan implementasi
Project ini fokus pada **konversi tampilan** dari desain ke ASP.NET Core MVC.
Logika bisnis seperti autentikasi nyata, upload file, approval workflow, dan perhitungan SAW belum dihubungkan ke database.

# Allocator-of-Smart-Space-Tech-Resource-Analysis-ASTRA-
