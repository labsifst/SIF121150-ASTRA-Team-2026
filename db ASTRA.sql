BEGIN;
CREATE EXTENSION IF NOT EXISTS "uuid-ossp";

CREATE TYPE user_role AS ENUM (
    'mahasiswa',
    'staf_akademik',
    'kepala_bagian',
    'wakil_dekan'
);

CREATE TYPE reservation_status AS ENUM (
    'diajukan',
    'diproses',
    'diverifikasi',
    'disetujui',
    'ditolak',
    'dibatalkan'
);

CREATE TYPE activity_type AS ENUM (
    'seminar',
    'rapat',
    'pelatihan',
    'ujian',
    'lomba',
    'ospek',
    'lainnya'
);

CREATE TYPE room_type AS ENUM (
    'ruang_kelas',
    'studio_ta',
    'laboratorium',
    'ruang_literasi',
    'sekretariat',
    'lobby',
    'ruang_rapat',
    'area_luar'
);

CREATE TYPE room_status AS ENUM (
    'aktif',
    'maintenance',
    'nonaktif'
);

CREATE TYPE slot_status AS ENUM (
    'tersedia',
    'terisi',
    'maintenance',
    'kuliah'
);

CREATE TABLE IF NOT EXISTS public.roles
(
    id          serial NOT NULL,
    role_name   user_role NOT NULL,
    description text,
    created_at  timestamp with time zone NOT NULL DEFAULT now(),
    CONSTRAINT roles_pkey PRIMARY KEY (id),
    CONSTRAINT roles_role_name_key UNIQUE (role_name)
);

CREATE TABLE IF NOT EXISTS public.users
(
    id                   uuid NOT NULL DEFAULT uuid_generate_v4(),
    username             character varying(50) NOT NULL,
    full_name            character varying(100) NOT NULL,
    password             text NOT NULL,
    email                character varying(150) NOT NULL,
    phone_number         character varying(20),
    profile_picture_path text,
    role_id              integer NOT NULL,
    is_active            boolean NOT NULL DEFAULT true,
    created_at           timestamp with time zone NOT NULL DEFAULT now(),
    updated_at           timestamp with time zone NOT NULL DEFAULT now(),
    CONSTRAINT users_pkey PRIMARY KEY (id),
    CONSTRAINT users_email_key UNIQUE (email),
    CONSTRAINT users_username_key UNIQUE (username)
);

CREATE TABLE IF NOT EXISTS public.sessions
(
    id         uuid NOT NULL DEFAULT uuid_generate_v4(),
    user_id    uuid NOT NULL,
    token      text NOT NULL,
    expires_at timestamp with time zone NOT NULL,
    created_at timestamp with time zone NOT NULL DEFAULT now(),
    CONSTRAINT sessions_pkey PRIMARY KEY (id),
    CONSTRAINT sessions_token_key UNIQUE (token)
);

-- ============================================================
-- TABEL: rooms
-- Kapasitas dalam bentuk range karena layout ruangan fleksibel:
--   capacity_min     = layout kursi penuh / theater
--   capacity_default = layout standar (patokan perhitungan SAW)
--   capacity_max     = tanpa kursi / lesehan / standing
--
-- facility_score dan rating DIHAPUS karena:
--   Fasilitas dikelola terpusat oleh akademik FST.
--   Semua ruangan bisa menggunakan fasilitas yang sama
--   asalkan masih tersedia di akademik.
--
-- requires_lab_permit ditambahkan karena:
--   Data penolakan 2025: "terkait peminjaman Laboratorium,
--   bisa ditanyakan ke Kepala Laboratorium"
-- ============================================================
CREATE TABLE IF NOT EXISTS public.rooms
(
    id                  uuid NOT NULL DEFAULT uuid_generate_v4(),
    room_name           character varying(100) NOT NULL,
    room_code           character varying(20),
    room_type           room_type NOT NULL DEFAULT 'ruang_kelas',
    floor               integer,
    building            character varying(50),
    location            character varying(150),
    capacity_min        integer NOT NULL DEFAULT 0,
    capacity_default    integer NOT NULL DEFAULT 0,
    capacity_max        integer NOT NULL DEFAULT 0,
    is_active           boolean NOT NULL DEFAULT true,
    status              room_status NOT NULL DEFAULT 'aktif',
    requires_lab_permit boolean NOT NULL DEFAULT false,
    notes               text,
    description         text,
    created_at          timestamp with time zone NOT NULL DEFAULT now(),
    updated_at          timestamp with time zone NOT NULL DEFAULT now(),
    CONSTRAINT rooms_pkey PRIMARY KEY (id),
    CONSTRAINT rooms_room_name_key UNIQUE (room_name),
    CONSTRAINT chk_capacity_range CHECK (
        capacity_min >= 0
        AND capacity_max >= capacity_min
        AND capacity_default >= capacity_min
        AND capacity_default <= capacity_max
    )
);

-- ============================================================
-- TABEL: reservations
-- DATE + TIME dipisah untuk efisiensi collision detection.
-- group_id untuk linking multi-ruangan dalam 1 pengajuan
-- (45% peminjaman 2025 adalah multi-ruangan).
-- nim, semester, prodi, no_surat dari data historis Google Form.
-- CHECK jam 05:00-17:00 dari aturan bisnis FST (data penolakan).
-- ============================================================
CREATE TABLE IF NOT EXISTS public.reservations
(
    id                uuid NOT NULL DEFAULT uuid_generate_v4(),
    group_id          uuid,
    user_id           uuid NOT NULL,
    room_id           uuid NOT NULL,

    -- Identitas pengaju
    nim               character varying(20),
    semester          integer,
    prodi             character varying(100),
    organization      character varying(150),

    -- Detail kegiatan
    activity_name     character varying(200) NOT NULL,
    activity_type     activity_type NOT NULL DEFAULT 'lainnya',
    participant_count integer NOT NULL,

    -- Jadwal (DATE + TIME terpisah untuk collision detection)
    reservation_date  date NOT NULL,
    start_time        time without time zone NOT NULL,
    end_time          time without time zone NOT NULL,

    -- Dokumen
    no_surat          character varying(100),
    tanggal_surat     date,
    document_path     text,

    -- Status & hasil SAW
    status            reservation_status NOT NULL DEFAULT 'diajukan',
    saw_score         numeric(10, 4),
    rejection_reason  text,
    notes             text,

    created_at        timestamp with time zone NOT NULL DEFAULT now(),
    updated_at        timestamp with time zone NOT NULL DEFAULT now(),

    CONSTRAINT reservations_pkey PRIMARY KEY (id),

    -- jam selesai harus setelah jam mulai
    CONSTRAINT chk_reservation_time
        CHECK (end_time > start_time),

    -- peserta minimal 1
    CONSTRAINT chk_participant_count
        CHECK (participant_count > 0),

    -- jam operasional FST: 05:00 - 17:00
    -- berdasarkan data penolakan: "batas kegiatan maksimal jam 17:00"
    CONSTRAINT chk_operational_hours
        CHECK (
            start_time >= '05:00:00'
            AND end_time <= '17:00:00'
        )
);

-- Index composite untuk collision detection
-- Query: WHERE room_id=? AND reservation_date=? AND status IN (...)
--        AND start_time < ? AND end_time > ?
CREATE INDEX IF NOT EXISTS idx_res_collision
    ON public.reservations(room_id, reservation_date, start_time, end_time);

CREATE INDEX IF NOT EXISTS idx_res_status
    ON public.reservations(status);

CREATE INDEX IF NOT EXISTS idx_res_user
    ON public.reservations(user_id);

CREATE INDEX IF NOT EXISTS idx_res_room
    ON public.reservations(room_id);

-- Index untuk multi-ruangan (group)
CREATE INDEX IF NOT EXISTS idx_res_group
    ON public.reservations(group_id)
    WHERE group_id IS NOT NULL;

-- Index untuk laporan per periode
CREATE INDEX IF NOT EXISTS idx_res_date
    ON public.reservations(reservation_date);

-- ============================================================
-- TABEL: schedules
-- Fungsi: kalender visual yang ditampilkan ke mahasiswa.
-- Bukan untuk collision detection (collision → tabel reservations).
-- Slot 'kuliah' = diisi jadwal perkuliahan reguler oleh staf.
-- ============================================================
CREATE TABLE IF NOT EXISTS public.schedules
(
    id             uuid NOT NULL DEFAULT uuid_generate_v4(),
    room_id        uuid NOT NULL,
    slot_date      date NOT NULL,
    start_time     time without time zone NOT NULL,
    end_time       time without time zone NOT NULL,
    status         slot_status NOT NULL DEFAULT 'tersedia',
    label          character varying(150),
    reservation_id uuid,
    created_at     timestamp with time zone NOT NULL DEFAULT now(),
    CONSTRAINT schedules_pkey PRIMARY KEY (id),
    CONSTRAINT chk_schedule_time
        CHECK (end_time > start_time)
);

CREATE INDEX IF NOT EXISTS idx_schedule_room_date
    ON public.schedules(room_id, slot_date);

-- ============================================================
-- TABEL: saw_criteria
-- Hanya 2 kriteria berdasarkan analisis data historis FST:
--   availability  = 0.60 (penolakan terbanyak: bentrok kuliah)
--   capacity_fit  = 0.40 (kapasitas fleksibel dengan range)
-- ============================================================
CREATE TABLE IF NOT EXISTS public.saw_criteria
(
    id          serial NOT NULL,
    name        character varying(100) NOT NULL,
    weight      numeric(5, 4) NOT NULL,
    description text,
    is_active   boolean NOT NULL DEFAULT true,
    updated_at  timestamp with time zone NOT NULL DEFAULT now(),
    CONSTRAINT saw_criteria_pkey PRIMARY KEY (id),
    CONSTRAINT saw_criteria_name_key UNIQUE (name),
    CONSTRAINT chk_weight_range
        CHECK (weight >= 0 AND weight <= 1)
);

-- ============================================================
-- TABEL: saw_scores
-- Menyimpan detail perhitungan SAW per ruangan per kriteria.
-- participant_count_ref: berapa peserta saat skor dihitung.
-- reservation_id: link ke pengajuan spesifik (nullable).
-- ============================================================
CREATE TABLE IF NOT EXISTS public.saw_scores
(
    room_id               uuid NOT NULL,
    criteria_id           integer NOT NULL,
    participant_count_ref integer,
    reservation_id        uuid,
    raw_value             numeric(10, 4) NOT NULL,
    normalized_value      numeric(10, 4),
    weighted_score        numeric(10, 4),
    calculated_at         timestamp with time zone NOT NULL DEFAULT now(),
    CONSTRAINT saw_scores_pkey PRIMARY KEY (room_id, criteria_id)
);

-- ============================================================
-- TABEL: approvals
-- Riwayat keputusan persetujuan dari setiap aktor.
-- ============================================================
CREATE TABLE IF NOT EXISTS public.approvals
(
    id             uuid NOT NULL DEFAULT uuid_generate_v4(),
    reservation_id uuid NOT NULL,
    approver_id    uuid NOT NULL,
    status         reservation_status NOT NULL,
    notes          text,
    action_date    timestamp with time zone NOT NULL DEFAULT now(),
    CONSTRAINT approvals_pkey PRIMARY KEY (id)
);

-- ============================================================
-- FOREIGN KEY CONSTRAINTS
-- ============================================================

-- users → roles
ALTER TABLE IF EXISTS public.users
    ADD CONSTRAINT users_role_id_fkey
    FOREIGN KEY (role_id) REFERENCES public.roles (id)
    ON UPDATE NO ACTION ON DELETE NO ACTION;
CREATE INDEX IF NOT EXISTS idx_users_role
    ON public.users(role_id);

-- sessions → users
ALTER TABLE IF EXISTS public.sessions
    ADD CONSTRAINT sessions_user_id_fkey
    FOREIGN KEY (user_id) REFERENCES public.users (id)
    ON UPDATE NO ACTION ON DELETE CASCADE;
CREATE INDEX IF NOT EXISTS idx_sessions_user
    ON public.sessions(user_id);

-- reservations → users
ALTER TABLE IF EXISTS public.reservations
    ADD CONSTRAINT reservations_user_id_fkey
    FOREIGN KEY (user_id) REFERENCES public.users (id)
    ON UPDATE NO ACTION ON DELETE NO ACTION;

-- reservations → rooms
ALTER TABLE IF EXISTS public.reservations
    ADD CONSTRAINT reservations_room_id_fkey
    FOREIGN KEY (room_id) REFERENCES public.rooms (id)
    ON UPDATE NO ACTION ON DELETE NO ACTION;

-- approvals → reservations (CASCADE: hapus reservasi = hapus approvalnya)
ALTER TABLE IF EXISTS public.approvals
    ADD CONSTRAINT approvals_reservation_id_fkey
    FOREIGN KEY (reservation_id) REFERENCES public.reservations (id)
    ON UPDATE NO ACTION ON DELETE CASCADE;
CREATE INDEX IF NOT EXISTS idx_approval_res
    ON public.approvals(reservation_id);

-- approvals → users (approver)
ALTER TABLE IF EXISTS public.approvals
    ADD CONSTRAINT approvals_approver_id_fkey
    FOREIGN KEY (approver_id) REFERENCES public.users (id)
    ON UPDATE NO ACTION ON DELETE NO ACTION;
CREATE INDEX IF NOT EXISTS idx_approval_approver
    ON public.approvals(approver_id);

-- schedules → rooms (CASCADE: hapus ruangan = hapus slotnya)
ALTER TABLE IF EXISTS public.schedules
    ADD CONSTRAINT schedules_room_id_fkey
    FOREIGN KEY (room_id) REFERENCES public.rooms (id)
    ON UPDATE NO ACTION ON DELETE CASCADE;

-- schedules → reservations (SET NULL: hapus reservasi = slot jadi NULL)
ALTER TABLE IF EXISTS public.schedules
    ADD CONSTRAINT schedules_reservation_id_fkey
    FOREIGN KEY (reservation_id) REFERENCES public.reservations (id)
    ON UPDATE NO ACTION ON DELETE SET NULL;

-- saw_scores → rooms (CASCADE)
ALTER TABLE IF EXISTS public.saw_scores
    ADD CONSTRAINT saw_scores_room_id_fkey
    FOREIGN KEY (room_id) REFERENCES public.rooms (id)
    ON UPDATE NO ACTION ON DELETE CASCADE;

-- saw_scores → saw_criteria (CASCADE)
ALTER TABLE IF EXISTS public.saw_scores
    ADD CONSTRAINT saw_scores_criteria_id_fkey
    FOREIGN KEY (criteria_id) REFERENCES public.saw_criteria (id)
    ON UPDATE NO ACTION ON DELETE CASCADE;

-- saw_scores → reservations (SET NULL)
ALTER TABLE IF EXISTS public.saw_scores
    ADD CONSTRAINT saw_scores_reservation_id_fkey
    FOREIGN KEY (reservation_id) REFERENCES public.reservations (id)
    ON UPDATE NO ACTION ON DELETE SET NULL;

-- ============================================================
-- VIEWS
-- ============================================================

-- Ruangan yang aktif dan bisa dipinjam
CREATE OR REPLACE VIEW public.v_available_rooms AS
SELECT
    r.id,
    r.room_name,
    r.room_code,
    r.room_type,
    r.floor,
    r.building,
    r.location,
    r.capacity_min,
    r.capacity_default,
    r.capacity_max,
    r.requires_lab_permit,
    r.notes,
    r.description
FROM public.rooms r
WHERE r.is_active = true
  AND r.status = 'aktif';

-- Reservasi yang sedang aktif (untuk collision detection)
CREATE OR REPLACE VIEW public.v_active_reservations AS
SELECT
    res.id,
    res.group_id,
    res.room_id,
    r.room_name,
    r.room_code,
    res.reservation_date,
    res.start_time,
    res.end_time,
    res.activity_name,
    res.organization,
    res.participant_count,
    res.status
FROM public.reservations res
JOIN public.rooms r ON res.room_id = r.id
WHERE res.status IN ('diajukan', 'diproses', 'diverifikasi', 'disetujui');

-- Pemakaian ruangan per hari (untuk kalkulasi availability di SAW)
CREATE OR REPLACE VIEW public.v_room_daily_usage AS
SELECT
    room_id,
    reservation_date,
    SUM(
        EXTRACT(EPOCH FROM (end_time - start_time)) / 3600
    )::numeric(10,2) AS total_hours_used,
    -- Total jam operasional = 12 jam (05:00 - 17:00)
    (12.0 - SUM(
        EXTRACT(EPOCH FROM (end_time - start_time)) / 3600
    ))::numeric(10,2) AS free_hours
FROM public.reservations
WHERE status IN ('diajukan', 'diproses', 'diverifikasi', 'disetujui')
GROUP BY room_id, reservation_date;

-- ============================================================
-- FUNGSI HELPER
-- ============================================================

-- Cek apakah dua interval waktu bertabrakan
CREATE OR REPLACE FUNCTION public.fn_is_time_overlapping(
    p_start_a time,
    p_end_a   time,
    p_start_b time,
    p_end_b   time
) RETURNS boolean
LANGUAGE sql IMMUTABLE AS $$
    SELECT p_start_a < p_end_b AND p_end_a > p_start_b;
$$;

-- Collision detection: kembalikan daftar reservasi yang bentrok
CREATE OR REPLACE FUNCTION public.fn_detect_collision(
    p_room_id        uuid,
    p_date           date,
    p_start_time     time,
    p_end_time       time,
    p_exclude_res_id uuid DEFAULT NULL
) RETURNS TABLE (
    conflicting_id   uuid,
    activity_name    varchar,
    organization     varchar,
    conflict_start   time,
    conflict_end     time
)
LANGUAGE sql STABLE AS $$
    SELECT
        id,
        activity_name,
        organization,
        start_time,
        end_time
    FROM public.reservations
    WHERE room_id = p_room_id
      AND reservation_date = p_date
      AND status IN ('diajukan', 'diproses', 'diverifikasi', 'disetujui')
      AND (p_exclude_res_id IS NULL OR id != p_exclude_res_id)
      AND public.fn_is_time_overlapping(
          p_start_time, p_end_time,
          start_time, end_time
      );
$$;

-- Hitung jam bebas ruangan di tanggal tertentu (untuk SAW availability)
CREATE OR REPLACE FUNCTION public.fn_get_free_hours(
    p_room_id uuid,
    p_date    date
) RETURNS numeric
LANGUAGE sql STABLE AS $$
    SELECT GREATEST(
        0,
        12.0 - COALESCE(
            (SELECT SUM(
                EXTRACT(EPOCH FROM (end_time - start_time)) / 3600
            )
            FROM public.reservations
            WHERE room_id = p_room_id
              AND reservation_date = p_date
              AND status IN ('diajukan', 'diproses', 'diverifikasi', 'disetujui')
            ), 0
        )
    )::numeric(10, 2);
$$;

-- Hitung capacity_fit score untuk SAW
-- Menggunakan capacity_default sebagai patokan ideal
CREATE OR REPLACE FUNCTION public.fn_capacity_fit(
    p_capacity_min     integer,
    p_capacity_default integer,
    p_capacity_max     integer,
    p_participant      integer
) RETURNS numeric
LANGUAGE sql IMMUTABLE AS $$
    SELECT CASE
        -- Peserta melebihi kapasitas maksimum: penalti berat
        WHEN p_participant > p_capacity_max
            THEN (p_capacity_max::numeric / p_participant) * 0.3

        -- Peserta di bawah kapasitas minimum (ruangan terlalu besar): penalti sedang
        WHEN p_participant < p_capacity_min
            THEN (p_participant::numeric / p_capacity_min) * 0.5

        -- Peserta dalam range: hitung kedekatan ke capacity_default
        -- Semakin dekat ke default = skor mendekati 1.0
        ELSE GREATEST(
            0.5,
            1.0 - ABS(p_participant - p_capacity_default)::numeric
                / NULLIF((p_capacity_max - p_capacity_min + 1), 0)
        )
    END;
$$;

-- ============================================================
-- SEED DATA
-- ============================================================

-- ROLES
INSERT INTO public.roles (role_name, description) VALUES
    ('mahasiswa',     'Pengguna yang mengajukan peminjaman ruangan'),
    ('staf_akademik', 'Staf yang memverifikasi dokumen pengajuan'),
    ('kepala_bagian', 'Kepala bagian yang memantau proses peminjaman'),
    ('wakil_dekan',   'Wakil Dekan 3 yang memberikan persetujuan akhir')
ON CONFLICT (role_name) DO NOTHING;

-- SAW CRITERIA
-- availability bobot 0.60 karena dari data 2024-2025:
--   penolakan terbanyak = "ruangan dipakai kuliah" = masalah ketersediaan
-- capacity_fit bobot 0.40 karena kapasitas fleksibel (range)
-- facility_score DIHAPUS karena fasilitas dikelola terpusat
INSERT INTO public.saw_criteria (name, weight, description, is_active) VALUES
    ('availability',
     0.6000,
     'Ketersediaan jam bebas ruangan di hari yang diminta. Dihitung dari 12 jam operasional (05:00-17:00) dikurangi total jam yang sudah terpakai reservasi aktif. Bobot tertinggi karena data historis 2024-2025 menunjukkan bentrok jadwal adalah alasan penolakan terbanyak.',
     true),
    ('capacity_fit',
     0.4000,
     'Kesesuaian kapasitas ruangan dengan jumlah peserta. Menggunakan capacity_default sebagai nilai ideal. Ruangan yang capacity_default-nya paling mendekati jumlah peserta mendapat skor tertinggi. Jika peserta di luar range (min-max) maka dikenai penalti.',
     true)
ON CONFLICT (name) DO NOTHING;

-- ROOMS — Gedung Terpadu FST (Lantai 6)
INSERT INTO public.rooms
    (room_name, room_code, room_type, floor, building,
     capacity_min, capacity_default, capacity_max,
     is_active, status, requires_lab_permit, notes)
VALUES
    ('Ruang 6.1', '6.1', 'ruang_kelas', 6, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 6.2', '6.2', 'ruang_kelas', 6, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 6.3', '6.3', 'ruang_kelas', 6, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 6.4', '6.4', 'ruang_kelas', 6, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 6.5', '6.5', 'ruang_kelas', 6, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 6.6', '6.6', 'ruang_kelas', 6, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 6.7', '6.7', 'ruang_kelas', 6, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 6.8', '6.8', 'ruang_kelas', 6, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL)
ON CONFLICT (room_name) DO NOTHING;

-- ROOMS — Gedung Terpadu FST (Lantai 7)
INSERT INTO public.rooms
    (room_name, room_code, room_type, floor, building,
     capacity_min, capacity_default, capacity_max,
     is_active, status, requires_lab_permit, notes)
VALUES
    ('Ruang 7.1',  '7.1',    'ruang_kelas', 7, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 7.2',  '7.2',    'ruang_kelas', 7, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 7.3',  '7.3',    'ruang_kelas', 7, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 7.4',  '7.4',    'ruang_kelas', 7, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 7.5',  '7.5',    'ruang_kelas', 7, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 7.6',  '7.6',    'ruang_kelas', 7, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 7.7',  '7.7',    'ruang_kelas', 7, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 7.8',  '7.8',    'ruang_kelas', 7, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 7.9',  '7.9',    'ruang_kelas', 7, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 7.10', '7.10',   'ruang_kelas', 7, 'Gedung Terpadu FST',
     40, 60, 80, true, 'aktif', false,
     'Ruang besar, sering dipakai untuk kegiatan skala besar'),
    ('Ruang 7.11', '7.11',   'ruang_kelas', 7, 'Gedung Terpadu FST',
     40, 60, 80, true, 'aktif', false,
     'Ruang besar, sering dipakai untuk kegiatan skala besar'),
    ('Lobby Lantai 7', 'LOBBY-7', 'lobby', 7, 'Gedung Terpadu FST',
     50, 100, 200, true, 'aktif', false,
     'Area terbuka, cocok untuk pameran atau registrasi peserta')
ON CONFLICT (room_name) DO NOTHING;

-- ROOMS — Gedung Terpadu FST (Lantai 8)
-- R.8.2 bukan ruang kelas reguler (dari data penolakan 2025)
INSERT INTO public.rooms
    (room_name, room_code, room_type, floor, building,
     capacity_min, capacity_default, capacity_max,
     is_active, status, requires_lab_permit, notes)
VALUES
    ('Ruang 8.1', '8.1', 'ruang_kelas', 8, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 8.2', '8.2', 'laboratorium', 8, 'Gedung Terpadu FST',
     20, 30, 40, true, 'aktif', true,
     'Bukan ruang kelas reguler. Hubungi kepala laboratorium sebelum mengajukan.'),
    ('Ruang 8.3', '8.3', 'ruang_kelas', 8, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 8.4', '8.4', 'ruang_kelas', 8, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 8.5', '8.5', 'ruang_kelas', 8, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 8.6', '8.6', 'ruang_kelas', 8, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 8.7', '8.7', 'ruang_kelas', 8, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 8.8', '8.8', 'ruang_kelas', 8, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Lab Komputer 2 Teknik Sipil', 'LAB-KOM-2', 'laboratorium', 8, 'Gedung Terpadu FST',
     20, 30, 40, true, 'aktif', true,
     'Lab komputer Teknik Sipil. Wajib izin kepala laboratorium.')
ON CONFLICT (room_name) DO NOTHING;

-- ROOMS — Gedung Terpadu FST (Lantai 9)
-- R.9.5 dinonaktifkan karena dari data 2025 sering tidak bisa dipakai
INSERT INTO public.rooms
    (room_name, room_code, room_type, floor, building,
     capacity_min, capacity_default, capacity_max,
     is_active, status, requires_lab_permit, notes)
VALUES
    ('Ruang 9.1', '9.1', 'ruang_kelas', 9, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 9.2', '9.2', 'ruang_kelas', 9, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 9.3', '9.3', 'ruang_kelas', 9, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 9.4', '9.4', 'ruang_kelas', 9, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 9.5', '9.5', 'ruang_kelas', 9, 'Gedung Terpadu FST',
     30, 40, 60, false, 'nonaktif', false,
     'Sering tidak dapat digunakan. Konfirmasi ke staf akademik sebelum mengajukan.'),
    ('Ruang 9.6', '9.6', 'ruang_kelas', 9, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 9.7', '9.7', 'ruang_kelas', 9, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 9.8', '9.8', 'ruang_kelas', 9, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL),
    ('Ruang 9.9', '9.9', 'ruang_kelas', 9, 'Gedung Terpadu FST',
     30, 40, 60, true, 'aktif', false, NULL)
ON CONFLICT (room_name) DO NOTHING;

-- ROOMS — Gedung Lab Saintek (Studio TA)
-- Studio TA Lt.5 Utara: 85x dipinjam di 2025, paling populer
-- Studio TA Lt.3 Selatan dinonaktifkan (dari data penolakan 2025)
INSERT INTO public.rooms
    (room_name, room_code, room_type, floor, building,
     capacity_min, capacity_default, capacity_max,
     is_active, status, requires_lab_permit, notes)
VALUES
    ('Studio TA Lantai 2 Utara', 'STA-2U', 'studio_ta', 2, 'Gedung Lab Saintek',
     30, 60, 100, true, 'aktif', false, NULL),
    ('Studio TA Lantai 2 Selatan', 'STA-2S', 'studio_ta', 2, 'Gedung Lab Saintek',
     30, 60, 100, true, 'aktif', false,
     'Konfirmasi ketersediaan ke staf akademik sebelum mengajukan'),
    ('Studio TA Lantai 3 Utara', 'STA-3U', 'studio_ta', 3, 'Gedung Lab Saintek',
     30, 60, 100, true, 'aktif', false, NULL),
    ('Studio TA Lantai 3 Selatan', 'STA-3S', 'studio_ta', 3, 'Gedung Lab Saintek',
     30, 60, 100, false, 'nonaktif', false,
     'Tidak dapat digunakan. Konfirmasi ke staf akademik.'),
    ('Studio TA Lantai 4 Utara', 'STA-4U', 'studio_ta', 4, 'Gedung Lab Saintek',
     30, 60, 100, true, 'aktif', false, NULL),
    ('Studio TA Lantai 4 Selatan', 'STA-4S', 'studio_ta', 4, 'Gedung Lab Saintek',
     30, 60, 100, true, 'aktif', false, NULL),
    ('Studio TA Lantai 5 Utara', 'STA-5U', 'studio_ta', 5, 'Gedung Lab Saintek',
     50, 100, 200, true, 'aktif', false,
     'Studio TA terbesar dan paling sering dipinjam. Cocok untuk event besar.'),
    ('Studio TA Lantai 5 Selatan', 'STA-5S', 'studio_ta', 5, 'Gedung Lab Saintek',
     30, 60, 100, true, 'aktif', false, NULL)
ON CONFLICT (room_name) DO NOTHING;

-- ROOMS — Gedung Lab Saintek (Ruang Khusus)
INSERT INTO public.rooms
    (room_name, room_code, room_type, floor, building,
     capacity_min, capacity_default, capacity_max,
     is_active, status, requires_lab_permit, notes)
VALUES
    ('Ruang Literasi Lantai 5', 'LITERASI-5', 'ruang_literasi', 5, 'Gedung Lab Saintek',
     20, 50, 80, true, 'aktif', false,
     'Sering dipinjam bersamaan dengan Studio TA Lt.5'),
    ('Sekretariat Bersama Lantai 5', 'SEKBER-5', 'sekretariat', 5, 'Gedung Lab Saintek',
     10, 20, 30, true, 'aktif', false,
     'Ruang kesekretariatan bersama untuk organisasi mahasiswa'),
    ('Lobby Lantai 1', 'LOBBY-1', 'lobby', 1, 'Gedung Terpadu FST',
     50, 100, 300, true, 'aktif', false,
     'Lobby utama gedung terpadu, cocok untuk kegiatan besar'),
    ('Lab PMP Lantai 6', 'LAB-PMP-6', 'laboratorium', 6, 'Gedung Lab Saintek',
     15, 25, 40, true, 'aktif', true,
     'Lab Pemberdayaan Masyarakat Pesisir. Wajib izin kepala laboratorium.'),
    ('Lab Komputer Lantai 3', 'LAB-KOM-3', 'laboratorium', 3, 'Gedung Lab Saintek',
     20, 30, 40, true, 'aktif', true,
     'Lab komputer. Wajib izin kepala laboratorium.'),
    ('Lab Falaq Lantai 3', 'LAB-FALAQ-3', 'laboratorium', 3, 'Gedung Lab Saintek',
     15, 25, 35, true, 'aktif', true,
     'Lab falak/astronomi. Wajib izin kepala laboratorium.'),
    ('Lab Pemodelan Lantai 3', 'LAB-MODEL-3', 'laboratorium', 3, 'Gedung Lab Saintek',
     15, 25, 35, true, 'aktif', true,
     'Lab pemodelan/komputasi. Wajib izin kepala laboratorium.'),
    ('Ruang Podcast FST', 'PODCAST', 'ruang_rapat', 2, 'Gedung Lab Saintek',
     5, 10, 15, true, 'aktif', false,
     'Hubungi tim media FST untuk peminjaman.')
ON CONFLICT (room_name) DO NOTHING;


CREATE TABLE IF NOT EXISTS public."__EFMigrationsHistory"
(
    "MigrationId" character varying(150) COLLATE pg_catalog."default" NOT NULL,
    "ProductVersion" character varying(32) COLLATE pg_catalog."default" NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

CREATE TABLE IF NOT EXISTS public.approvals
(
    id uuid NOT NULL DEFAULT uuid_generate_v4(),
    reservation_id uuid NOT NULL,
    approver_id uuid NOT NULL,
    status text COLLATE pg_catalog."default" NOT NULL,
    notes text COLLATE pg_catalog."default",
    action_date timestamp with time zone NOT NULL DEFAULT now(),
    CONSTRAINT approvals_pkey PRIMARY KEY (id)
);

CREATE TABLE IF NOT EXISTS public.reservations
(
    id uuid NOT NULL DEFAULT uuid_generate_v4(),
    group_id uuid,
    user_id uuid NOT NULL,
    room_id uuid NOT NULL,
    nim character varying(20) COLLATE pg_catalog."default",
    semester integer,
    prodi character varying(100) COLLATE pg_catalog."default",
    organization character varying(150) COLLATE pg_catalog."default",
    activity_name character varying(200) COLLATE pg_catalog."default" NOT NULL,
    activity_type activity_type NOT NULL DEFAULT 'lainnya'::activity_type,
    participant_count integer NOT NULL,
    reservation_date date NOT NULL,
    start_time time without time zone NOT NULL,
    end_time time without time zone NOT NULL,
    no_surat character varying(100) COLLATE pg_catalog."default",
    tanggal_surat date,
    document_path text COLLATE pg_catalog."default",
    status reservation_status NOT NULL DEFAULT 'diajukan'::reservation_status,
    saw_score numeric(10, 4),
    rejection_reason text COLLATE pg_catalog."default",
    notes text COLLATE pg_catalog."default",
    created_at timestamp with time zone NOT NULL DEFAULT now(),
    updated_at timestamp with time zone NOT NULL DEFAULT now(),
    proposal_path text COLLATE pg_catalog."default",
    signature_path text COLLATE pg_catalog."default",
    "NodinNumber" text COLLATE pg_catalog."default",
    "NodinPath" text COLLATE pg_catalog."default",
    CONSTRAINT reservations_pkey PRIMARY KEY (id)
);

CREATE TABLE IF NOT EXISTS public.roles
(
    id serial NOT NULL,
    role_name user_role NOT NULL,
    description text COLLATE pg_catalog."default",
    created_at timestamp with time zone NOT NULL DEFAULT now(),
    CONSTRAINT roles_pkey PRIMARY KEY (id),
    CONSTRAINT roles_role_name_key UNIQUE (role_name)
);

CREATE TABLE IF NOT EXISTS public.rooms
(
    id uuid NOT NULL DEFAULT uuid_generate_v4(),
    room_name character varying(100) COLLATE pg_catalog."default" NOT NULL,
    room_code character varying(20) COLLATE pg_catalog."default",
    room_type room_type NOT NULL DEFAULT 'ruang_kelas'::room_type,
    floor integer,
    building character varying(50) COLLATE pg_catalog."default",
    location character varying(150) COLLATE pg_catalog."default",
    capacity_min integer NOT NULL DEFAULT 0,
    capacity_default integer NOT NULL DEFAULT 0,
    capacity_max integer NOT NULL DEFAULT 0,
    is_active boolean NOT NULL DEFAULT true,
    status room_status NOT NULL DEFAULT 'aktif'::room_status,
    requires_lab_permit boolean NOT NULL DEFAULT false,
    notes text COLLATE pg_catalog."default",
    description text COLLATE pg_catalog."default",
    created_at timestamp with time zone NOT NULL DEFAULT now(),
    updated_at timestamp with time zone NOT NULL DEFAULT now(),
    image_urls text[] COLLATE pg_catalog."default" NOT NULL DEFAULT '{}'::text[],
    CONSTRAINT rooms_pkey PRIMARY KEY (id),
    CONSTRAINT rooms_room_name_key UNIQUE (room_name)
);

CREATE TABLE IF NOT EXISTS public.saw_criteria
(
    id serial NOT NULL,
    name character varying(100) COLLATE pg_catalog."default" NOT NULL,
    weight numeric(5, 4) NOT NULL,
    description text COLLATE pg_catalog."default",
    is_active boolean NOT NULL DEFAULT true,
    updated_at timestamp with time zone NOT NULL DEFAULT now(),
    CONSTRAINT saw_criteria_pkey PRIMARY KEY (id),
    CONSTRAINT saw_criteria_name_key UNIQUE (name)
);

CREATE TABLE IF NOT EXISTS public.saw_scores
(
    room_id uuid NOT NULL,
    criteria_id integer NOT NULL,
    participant_count_ref integer,
    reservation_id uuid,
    raw_value numeric(10, 4) NOT NULL,
    normalized_value numeric(10, 4),
    weighted_score numeric(10, 4),
    calculated_at timestamp with time zone NOT NULL DEFAULT now(),
    CONSTRAINT saw_scores_pkey PRIMARY KEY (room_id, criteria_id)
);

CREATE TABLE IF NOT EXISTS public.schedules
(
    id uuid NOT NULL DEFAULT uuid_generate_v4(),
    room_id uuid NOT NULL,
    slot_date date NOT NULL,
    start_time time without time zone NOT NULL,
    end_time time without time zone NOT NULL,
    status slot_status NOT NULL DEFAULT 'tersedia'::slot_status,
    label character varying(150) COLLATE pg_catalog."default",
    reservation_id uuid,
    created_at timestamp with time zone NOT NULL DEFAULT now(),
    CONSTRAINT schedules_pkey PRIMARY KEY (id)
);

CREATE TABLE IF NOT EXISTS public.sessions
(
    id uuid NOT NULL DEFAULT uuid_generate_v4(),
    user_id uuid NOT NULL,
    token text COLLATE pg_catalog."default" NOT NULL,
    expires_at timestamp with time zone NOT NULL,
    created_at timestamp with time zone NOT NULL DEFAULT now(),
    CONSTRAINT sessions_pkey PRIMARY KEY (id),
    CONSTRAINT sessions_token_key UNIQUE (token)
);

CREATE TABLE IF NOT EXISTS public.users
(
    id uuid NOT NULL DEFAULT uuid_generate_v4(),
    username character varying(50) COLLATE pg_catalog."default" NOT NULL,
    full_name character varying(100) COLLATE pg_catalog."default" NOT NULL,
    password text COLLATE pg_catalog."default" NOT NULL,
    email character varying(150) COLLATE pg_catalog."default" NOT NULL,
    phone_number character varying(20) COLLATE pg_catalog."default",
    profile_picture_path text COLLATE pg_catalog."default",
    role_id integer NOT NULL,
    is_active boolean NOT NULL DEFAULT true,
    created_at timestamp with time zone NOT NULL DEFAULT now(),
    updated_at timestamp with time zone NOT NULL DEFAULT now(),
    nim character varying(20) COLLATE pg_catalog."default",
    nip character varying(30) COLLATE pg_catalog."default",
    CONSTRAINT users_pkey PRIMARY KEY (id),
    CONSTRAINT users_email_key UNIQUE (email),
    CONSTRAINT users_nim_unique UNIQUE (nim),
    CONSTRAINT users_nip_unique UNIQUE (nip),
    CONSTRAINT users_username_key UNIQUE (username)
);

ALTER TABLE IF EXISTS public.approvals
    ADD CONSTRAINT approvals_approver_id_fkey FOREIGN KEY (approver_id)
    REFERENCES public.users (id) MATCH SIMPLE
    ON UPDATE NO ACTION
    ON DELETE NO ACTION;
CREATE INDEX IF NOT EXISTS idx_approval_approver
    ON public.approvals(approver_id);


ALTER TABLE IF EXISTS public.approvals
    ADD CONSTRAINT approvals_reservation_id_fkey FOREIGN KEY (reservation_id)
    REFERENCES public.reservations (id) MATCH SIMPLE
    ON UPDATE NO ACTION
    ON DELETE CASCADE;
CREATE INDEX IF NOT EXISTS idx_approval_res
    ON public.approvals(reservation_id);


ALTER TABLE IF EXISTS public.reservations
    ADD CONSTRAINT reservations_room_id_fkey FOREIGN KEY (room_id)
    REFERENCES public.rooms (id) MATCH SIMPLE
    ON UPDATE NO ACTION
    ON DELETE NO ACTION;
CREATE INDEX IF NOT EXISTS idx_res_room
    ON public.reservations(room_id);


ALTER TABLE IF EXISTS public.reservations
    ADD CONSTRAINT reservations_user_id_fkey FOREIGN KEY (user_id)
    REFERENCES public.users (id) MATCH SIMPLE
    ON UPDATE NO ACTION
    ON DELETE NO ACTION;
CREATE INDEX IF NOT EXISTS idx_res_user
    ON public.reservations(user_id);


ALTER TABLE IF EXISTS public.saw_scores
    ADD CONSTRAINT saw_scores_criteria_id_fkey FOREIGN KEY (criteria_id)
    REFERENCES public.saw_criteria (id) MATCH SIMPLE
    ON UPDATE NO ACTION
    ON DELETE CASCADE;


ALTER TABLE IF EXISTS public.saw_scores
    ADD CONSTRAINT saw_scores_reservation_id_fkey FOREIGN KEY (reservation_id)
    REFERENCES public.reservations (id) MATCH SIMPLE
    ON UPDATE NO ACTION
    ON DELETE SET NULL;


ALTER TABLE IF EXISTS public.saw_scores
    ADD CONSTRAINT saw_scores_room_id_fkey FOREIGN KEY (room_id)
    REFERENCES public.rooms (id) MATCH SIMPLE
    ON UPDATE NO ACTION
    ON DELETE CASCADE;


ALTER TABLE IF EXISTS public.schedules
    ADD CONSTRAINT schedules_reservation_id_fkey FOREIGN KEY (reservation_id)
    REFERENCES public.reservations (id) MATCH SIMPLE
    ON UPDATE NO ACTION
    ON DELETE SET NULL;


ALTER TABLE IF EXISTS public.schedules
    ADD CONSTRAINT schedules_room_id_fkey FOREIGN KEY (room_id)
    REFERENCES public.rooms (id) MATCH SIMPLE
    ON UPDATE NO ACTION
    ON DELETE CASCADE;


ALTER TABLE IF EXISTS public.sessions
    ADD CONSTRAINT sessions_user_id_fkey FOREIGN KEY (user_id)
    REFERENCES public.users (id) MATCH SIMPLE
    ON UPDATE NO ACTION
    ON DELETE CASCADE;
CREATE INDEX IF NOT EXISTS idx_sessions_user
    ON public.sessions(user_id);


ALTER TABLE IF EXISTS public.users
    ADD CONSTRAINT users_role_id_fkey FOREIGN KEY (role_id)
    REFERENCES public.roles (id) MATCH SIMPLE
    ON UPDATE NO ACTION
    ON DELETE NO ACTION;
CREATE INDEX IF NOT EXISTS idx_users_role
    ON public.users(role_id);

-- Menambah status "dikembalikan" (revisi) pada enum reservation_status.
-- Jalankan SEKALI di database ASTRA (di luar transaksi bila PostgreSQL < 12).
ALTER TYPE reservation_status ADD VALUE IF NOT EXISTS 'dikembalikan';

-- Data lama: revisi sebelumnya dicatat sebagai baris 'diajukan' yang berisi catatan staf
-- (dan mengisi rejection_reason). Ubah menjadi 'dikembalikan' agar konsisten.
-- Aman dijalankan setelah ALTER TYPE di atas ter-commit.
UPDATE approvals a
SET status = 'dikembalikan'
WHERE a.status = 'diajukan'
  AND a.notes IS NOT NULL
  AND EXISTS (
        SELECT 1 FROM reservations r
        WHERE r.id = a.reservation_id
          AND r.rejection_reason IS NOT NULL
          AND r.rejection_reason = a.notes)
  AND NOT EXISTS (
        SELECT 1 FROM approvals a2
        WHERE a2.reservation_id = a.reservation_id
          AND a2.action_date > a.action_date
          AND a2.status IN ('disetujui','ditolak'));

-- Alasan penolakan hanya untuk pengajuan yang benar-benar ditolak.
UPDATE reservations r
SET rejection_reason = NULL
WHERE r.rejection_reason IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM approvals a WHERE a.reservation_id = r.id AND a.status = 'ditolak');

END;