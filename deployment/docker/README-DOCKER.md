# ASTRA — Docker & CI/CD

Paket ini menyiapkan tiga service: ASP.NET Core MVC (.NET 8), Python FastAPI Model API, dan PostgreSQL 16. Model API hanya diekspos di jaringan internal Compose; endpoint publik yang dipublikasikan adalah aplikasi web pada port 8080.

## 1. Prasyarat lokal

- Docker Engine / Docker Desktop
- Docker Compose V2 (`docker compose`)
- Git

## 2. Menjalankan seluruh stack secara lokal

1. Salin `.env.example` menjadi `.env`.
2. Ganti `POSTGRES_PASSWORD` dengan password acak yang kuat (gunakan karakter alfanumerik untuk menghindari masalah parsing connection string pada contoh Compose).
3. Jalankan:

   ```bash
   docker compose up -d --build
   ```

4. Periksa status:

   ```bash
   docker compose ps
   docker compose logs -f astra-web model-api
   ```

5. Buka `http://localhost:8080`.

Database, file unggahan, dan file model RankNet disimpan pada named volume Docker agar tetap ada ketika container dibuat ulang.

## 3. Jika PostgreSQL disediakan kampus

Gunakan `docker-compose.external-db.yml` (bukan `docker-compose.yml`). Atur variabel berikut di `.env` pada server:

- `ASTRA_WEB_IMAGE`
- `ASTRA_MODEL_API_IMAGE`
- `ASTRA_CONNECTION_STRING` — connection string PostgreSQL dari administrator kampus.
- `ASTRA_PORT`
- SMTP variables jika fitur email digunakan.

Jalankan:

```bash
docker compose -f docker-compose.external-db.yml up -d
```

Pastikan server/container dapat menjangkau host PostgreSQL kampus, port database diizinkan oleh firewall, dan database serta user sudah dibuat.

## 4. GitHub Container Registry dan otomatisasi build

Workflow `.github/workflows/deploy.yml` berjalan saat ada push ke branch `main` atau dijalankan manual. Workflow membangun dua image dan menerbitkannya ke GHCR:

- `ghcr.io/<owner>/<repository>-astra-web:latest`
- `ghcr.io/<owner>/<repository>-astra-model-api:latest`

Pastikan repository GitHub mengaktifkan Actions dan workflow memiliki izin `Packages: Read and write` (workflow ini sudah meminta `packages: write`). Setelah push pertama berhasil, sesuaikan nama image pada `.env` server.

### Mengaktifkan deployment SSH otomatis

Deployment SSH sengaja tidak aktif secara default karena alamat dan kebijakan server kampus belum diketahui. Setelah administrator memberikan akses dan menyetujui mekanisme deployment:

1. Siapkan folder deployment pada server, misalnya `/opt/astra`.
2. Salin `docker-compose.yml` atau `docker-compose.external-db.yml` ke folder tersebut sesuai lokasi PostgreSQL.
3. Buat `.env` server secara manual. Jangan commit file ini ke GitHub. Tambahkan `COMPOSE_FILE=docker-compose.external-db.yml` agar perintah `docker compose` pada workflow SSH menggunakan konfigurasi database eksternal.
4. Tambahkan GitHub Actions repository secrets:
   - `SERVER_HOST`
   - `SERVER_USER`
   - `SERVER_SSH_KEY` (private key khusus deployment)
   - `GHCR_USERNAME`
   - `GHCR_READ_TOKEN` (token read-only untuk pull image private)
5. Tambahkan repository variables:
   - `DEPLOY_ENABLED=true`
   - `DEPLOY_PATH=/opt/astra`
6. Pastikan user SSH diizinkan menjalankan Docker Compose tanpa interaksi password dan firewall mengizinkan koneksi SSH dari GitHub-hosted runners sesuai kebijakan kampus.

Jika `DEPLOY_ENABLED` tidak disetel ke `true`, workflow hanya build dan push image; tidak mencoba mengakses server.

## 5. Database dan migrasi

Compose lokal membuat PostgreSQL kosong dengan volume persisten. Image aplikasi **tidak otomatis menjalankan migrasi** saat startup, untuk menghindari perubahan skema tanpa persetujuan operator. ZIP source yang diterima hanya memuat satu migrasi bernama `20261010055742_AddNodinFields` beserta model snapshot; migrasi baseline untuk membuat seluruh tabel dari database kosong dan file dump SQL awal tidak disertakan. Karena itu, script idempotent dari source saat ini belum tentu dapat membangun database ASTRA dari nol. Minta file `db ASTRA.sql`/dump skema terbaru atau migrasi awal yang lengkap sebelum provisioning database baru.

Sebelum aplikasi digunakan, administrator/developer harus membuat database dan menerapkan migrasi EF Core yang sesuai. Dari lingkungan pengembangan yang memiliki .NET SDK dan `dotnet-ef` versi 8.0.25:

```bash
dotnet tool install --global dotnet-ef --version 8.0.25
dotnet ef migrations script --idempotent -o astra-migrations.sql
```

Tinjau script tersebut, lalu terapkan ke database target melalui prosedur DBA kampus (misalnya `psql`). Jangan jalankan script ke database produksi sebelum backup dan persetujuan administrator.

## 6. Environment variables

| Variable | Kegunaan |
|---|---|
| `POSTGRES_DB` | Nama database Compose lokal |
| `POSTGRES_USER` | User database Compose lokal |
| `POSTGRES_PASSWORD` | Password database Compose lokal |
| `ASTRA_CONNECTION_STRING` | Connection string untuk database eksternal kampus |
| `ASTRA_WEB_IMAGE` | Image ASP.NET Core di GHCR |
| `ASTRA_MODEL_API_IMAGE` | Image Python API di GHCR |
| `ASTRA_PORT` | Port host untuk website (default 8080) |
| `SMTP_HOST`, `SMTP_PORT` | Server SMTP |
| `SMTP_USERNAME`, `SMTP_PASSWORD` | Credential SMTP |
| `SMTP_FROM_ADDRESS`, `SMTP_FROM_NAME` | Identitas pengirim email |

Simpan nilai rahasia hanya pada `.env` server atau GitHub Secrets. Jangan commit `.env`.

## 7. Catatan kompatibilitas dan pekerjaan sebelum produksi

1. **OCR Linux perlu uji integrasi.** Konversi buffer PDF ke PNG telah dialihkan dari `System.Drawing` ke SkiaSharp agar lebih sesuai untuk Linux. Namun, Docnet/PDFium dan binding native Tesseract tetap harus diverifikasi pada arsitektur server kampus serta diuji dengan PDF dan gambar nyata sebelum fitur OCR dinyatakan siap.
2. **Native runtime.** Dockerfile memasang paket OS Tesseract dan Leptonica; pastikan versi/arsitektur native yang dibutuhkan paket NuGet `Tesseract` dan `Docnet.Core` tersedia pada image hasil build.
3. **HTTPS/reverse proxy.** Container web melayani HTTP pada port 8080. TLS/HTTPS sebaiknya diterminasi oleh reverse proxy kampus (Nginx/Traefik/load balancer). Administrator perlu mengatur forwarded headers dan kebijakan cookie secure sesuai topologi proxy sebelum produksi.
4. **Email.** Credential SMTP yang sebelumnya tertanam di source sudah dipindahkan ke konfigurasi `Smtp__*`. Jika credential lama pernah berada di Git/ZIP yang dibagikan, segera cabut/ganti app password tersebut dan buat credential baru.
5. **Autentikasi aplikasi.** Pemeriksaan source menunjukkan `AuthService` membandingkan password secara langsung dengan nilai di database. Ini bukan masalah Docker, tetapi perlu diperbaiki menjadi password hashing yang aman sebelum aplikasi dipublikasikan untuk penggunaan produksi.
6. **CollisionController.** Controller masih memiliki contoh jadwal statis untuk prediksi collision. Konfigurasi URL API sudah dibuat kompatibel dengan jaringan Docker, tetapi logika data jadwal tersebut perlu ditinjau terpisah.
7. **PostgreSQL backup.** Named volume bukan pengganti backup. Administrator harus menetapkan jadwal backup, retensi, dan uji restore.
8. **Resource server.** Ukuran model dan OCR data memerlukan alokasi CPU/RAM/disk yang memadai. Minta administrator kampus memastikan arsitektur server `linux/amd64` atau sesuaikan build platform.

## 8. Perintah operasional

```bash
# Melihat status

docker compose ps

# Melihat log

docker compose logs -f astra-web model-api

# Mengambil image terbaru dan memperbarui container

docker compose pull
docker compose up -d --remove-orphans

# Menghentikan container (volume tidak dihapus)

docker compose down

# PERHATIAN: menghapus volume juga akan menghapus database/unggahan/model tersimpan
# docker compose down -v
```


## PostgreSQL initialization (fresh database)

The bundled PostgreSQL service mounts `database/init/01-init.sql` into
`/docker-entrypoint-initdb.d/`. The official PostgreSQL image executes this
script only when `postgres_data` is initialized for the first time. It creates
the ASTRA schema, functions, views, indexes, roles, SAW criteria, and room seed
data. The script includes the `AddNodinFields` columns and records that EF Core
migration in `__EFMigrationsHistory` so EF does not try to add those columns
again.

**Important:** initialization scripts are not re-run on container restart or
when the image is updated. Do not delete `postgres_data` on a live deployment.
For an existing campus PostgreSQL database, use `docker-compose.external-db.yml`
and have the database administrator apply the reviewed SQL as a controlled
migration/restore operation. Back up the database before applying schema changes.

The supplied SQL was a combined schema/export file. The packaged
`database/init/01-init.sql` is a normalized fresh-install script based on its
first complete schema/seed section, reconciled with later columns present in
the export and the current EF Core model. It deliberately avoids repeating the
second set of `CREATE TABLE` and foreign-key declarations from the combined dump.
