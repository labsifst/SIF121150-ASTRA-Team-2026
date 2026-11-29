--
-- PostgreSQL database dump
--

-- Dumped from database version 17.2
-- Dumped by pg_dump version 17.2

SET statement_timeout = 0;
SET lock_timeout = 0;
SET idle_in_transaction_session_timeout = 0;
SET transaction_timeout = 0;
SET client_encoding = 'UTF8';
SET standard_conforming_strings = on;
SELECT pg_catalog.set_config('search_path', '', false);
SET check_function_bodies = false;
SET xmloption = content;
SET client_min_messages = warning;
SET row_security = off;

--
-- Name: uuid-ossp; Type: EXTENSION; Schema: -; Owner: -
--

CREATE EXTENSION IF NOT EXISTS "uuid-ossp" WITH SCHEMA public;


--
-- Name: EXTENSION "uuid-ossp"; Type: COMMENT; Schema: -; Owner: -
--

COMMENT ON EXTENSION "uuid-ossp" IS 'generate universally unique identifiers (UUIDs)';


--
-- Name: activity_type; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.activity_type AS ENUM (
    'seminar',
    'rapat',
    'pelatihan',
    'ujian',
    'lomba',
    'ospek',
    'lainnya'
);


--
-- Name: reservation_status; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.reservation_status AS ENUM (
    'diajukan',
    'diproses',
    'diverifikasi',
    'disetujui',
    'ditolak',
    'dibatalkan',
    'dikembalikan'
);


--
-- Name: room_status; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.room_status AS ENUM (
    'aktif',
    'maintenance',
    'nonaktif'
);


--
-- Name: room_type; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.room_type AS ENUM (
    'ruang_kelas',
    'studio_ta',
    'laboratorium',
    'ruang_literasi',
    'sekretariat',
    'lobby',
    'ruang_rapat',
    'area_luar'
);


--
-- Name: slot_status; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.slot_status AS ENUM (
    'tersedia',
    'terisi',
    'maintenance',
    'kuliah'
);


--
-- Name: user_role; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.user_role AS ENUM (
    'mahasiswa',
    'staf_akademik',
    'kepala_bagian',
    'wakil_dekan',
    'kaprodi',
    'dosen'
);


--
-- Name: fn_capacity_fit(integer, integer, integer, integer); Type: FUNCTION; Schema: public; Owner: -
--

CREATE FUNCTION public.fn_capacity_fit(p_capacity_min integer, p_capacity_default integer, p_capacity_max integer, p_participant integer) RETURNS numeric
    LANGUAGE sql IMMUTABLE
    AS $$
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


--
-- Name: fn_detect_collision(uuid, date, time without time zone, time without time zone, uuid); Type: FUNCTION; Schema: public; Owner: -
--

CREATE FUNCTION public.fn_detect_collision(p_room_id uuid, p_date date, p_start_time time without time zone, p_end_time time without time zone, p_exclude_res_id uuid DEFAULT NULL::uuid) RETURNS TABLE(conflicting_id uuid, activity_name character varying, organization character varying, conflict_start time without time zone, conflict_end time without time zone)
    LANGUAGE sql STABLE
    AS $$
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


--
-- Name: fn_get_free_hours(uuid, date); Type: FUNCTION; Schema: public; Owner: -
--

CREATE FUNCTION public.fn_get_free_hours(p_room_id uuid, p_date date) RETURNS numeric
    LANGUAGE sql STABLE
    AS $$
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


--
-- Name: fn_is_time_overlapping(time without time zone, time without time zone, time without time zone, time without time zone); Type: FUNCTION; Schema: public; Owner: -
--

CREATE FUNCTION public.fn_is_time_overlapping(p_start_a time without time zone, p_end_a time without time zone, p_start_b time without time zone, p_end_b time without time zone) RETURNS boolean
    LANGUAGE sql IMMUTABLE
    AS $$
    SELECT p_start_a < p_end_b AND p_end_a > p_start_b;
$$;


SET default_tablespace = '';

SET default_table_access_method = heap;

--
-- Name: __EFMigrationsHistory; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public."__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL
);


--
-- Name: approvals; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.approvals (
    id uuid DEFAULT public.uuid_generate_v4() NOT NULL,
    reservation_id uuid NOT NULL,
    approver_id uuid NOT NULL,
    status text NOT NULL,
    notes text,
    action_date timestamp with time zone DEFAULT now() NOT NULL
);


--
-- Name: reservations; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.reservations (
    id uuid DEFAULT public.uuid_generate_v4() NOT NULL,
    group_id uuid,
    user_id uuid NOT NULL,
    room_id uuid NOT NULL,
    nim character varying(20),
    semester integer,
    prodi character varying(100),
    organization character varying(150),
    activity_name character varying(200) NOT NULL,
    activity_type public.activity_type DEFAULT 'lainnya'::public.activity_type NOT NULL,
    participant_count integer NOT NULL,
    reservation_date date NOT NULL,
    start_time time without time zone NOT NULL,
    end_time time without time zone NOT NULL,
    no_surat character varying(100),
    tanggal_surat date,
    document_path text,
    status public.reservation_status DEFAULT 'diajukan'::public.reservation_status NOT NULL,
    saw_score numeric(10,4),
    rejection_reason text,
    notes text,
    created_at timestamp with time zone DEFAULT now() NOT NULL,
    updated_at timestamp with time zone DEFAULT now() NOT NULL,
    proposal_path text,
    signature_path text,
    "NodinNumber" text,
    "NodinPath" text,
    CONSTRAINT chk_operational_hours CHECK (((start_time >= '05:00:00'::time without time zone) AND (end_time <= '17:00:00'::time without time zone))),
    CONSTRAINT chk_participant_count CHECK ((participant_count > 0)),
    CONSTRAINT chk_reservation_time CHECK ((end_time > start_time))
);


--
-- Name: roles; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.roles (
    id integer NOT NULL,
    role_name public.user_role NOT NULL,
    description text,
    created_at timestamp with time zone DEFAULT now() NOT NULL
);


--
-- Name: roles_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE public.roles_id_seq
    AS integer
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: roles_id_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE public.roles_id_seq OWNED BY public.roles.id;


--
-- Name: rooms; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.rooms (
    id uuid DEFAULT public.uuid_generate_v4() NOT NULL,
    room_name character varying(100) NOT NULL,
    room_code character varying(20),
    room_type public.room_type DEFAULT 'ruang_kelas'::public.room_type NOT NULL,
    floor integer,
    building character varying(50),
    location character varying(150),
    capacity_min integer DEFAULT 0 NOT NULL,
    capacity_default integer DEFAULT 0 NOT NULL,
    capacity_max integer DEFAULT 0 NOT NULL,
    is_active boolean DEFAULT true NOT NULL,
    status public.room_status DEFAULT 'aktif'::public.room_status NOT NULL,
    requires_lab_permit boolean DEFAULT false NOT NULL,
    notes text,
    description text,
    created_at timestamp with time zone DEFAULT now() NOT NULL,
    updated_at timestamp with time zone DEFAULT now() NOT NULL,
    image_urls text[] DEFAULT '{}'::text[] NOT NULL,
    CONSTRAINT chk_capacity_range CHECK (((capacity_min >= 0) AND (capacity_max >= capacity_min) AND (capacity_default >= capacity_min) AND (capacity_default <= capacity_max)))
);


--
-- Name: saw_criteria; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.saw_criteria (
    id integer NOT NULL,
    name character varying(100) NOT NULL,
    weight numeric(5,4) NOT NULL,
    description text,
    is_active boolean DEFAULT true NOT NULL,
    updated_at timestamp with time zone DEFAULT now() NOT NULL,
    CONSTRAINT chk_weight_range CHECK (((weight >= (0)::numeric) AND (weight <= (1)::numeric)))
);


--
-- Name: saw_criteria_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE public.saw_criteria_id_seq
    AS integer
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: saw_criteria_id_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE public.saw_criteria_id_seq OWNED BY public.saw_criteria.id;


--
-- Name: saw_scores; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.saw_scores (
    room_id uuid NOT NULL,
    criteria_id integer NOT NULL,
    participant_count_ref integer,
    reservation_id uuid,
    raw_value numeric(10,4) NOT NULL,
    normalized_value numeric(10,4),
    weighted_score numeric(10,4),
    calculated_at timestamp with time zone DEFAULT now() NOT NULL
);


--
-- Name: schedules; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.schedules (
    id uuid DEFAULT public.uuid_generate_v4() NOT NULL,
    room_id uuid NOT NULL,
    slot_date date NOT NULL,
    start_time time without time zone NOT NULL,
    end_time time without time zone NOT NULL,
    status public.slot_status DEFAULT 'tersedia'::public.slot_status NOT NULL,
    label character varying(150),
    reservation_id uuid,
    created_at timestamp with time zone DEFAULT now() NOT NULL,
    CONSTRAINT chk_schedule_time CHECK ((end_time > start_time))
);


--
-- Name: sessions; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.sessions (
    id uuid DEFAULT public.uuid_generate_v4() NOT NULL,
    user_id uuid NOT NULL,
    token text NOT NULL,
    expires_at timestamp with time zone NOT NULL,
    created_at timestamp with time zone DEFAULT now() NOT NULL
);


--
-- Name: users; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.users (
    id uuid DEFAULT public.uuid_generate_v4() NOT NULL,
    username character varying(50) NOT NULL,
    full_name character varying(100) NOT NULL,
    password text NOT NULL,
    email character varying(150) NOT NULL,
    phone_number character varying(20),
    profile_picture_path text,
    role_id integer NOT NULL,
    is_active boolean DEFAULT true NOT NULL,
    created_at timestamp with time zone DEFAULT now() NOT NULL,
    updated_at timestamp with time zone DEFAULT now() NOT NULL,
    nim character varying(20),
    nip character varying(30),
    CONSTRAINT chk_user_identity CHECK ((((nim IS NOT NULL) AND (nip IS NULL)) OR ((nim IS NULL) AND (nip IS NOT NULL))))
);


--
-- Name: v_active_reservations; Type: VIEW; Schema: public; Owner: -
--

CREATE VIEW public.v_active_reservations AS
 SELECT res.id,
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
   FROM (public.reservations res
     JOIN public.rooms r ON ((res.room_id = r.id)))
  WHERE (res.status = ANY (ARRAY['diajukan'::public.reservation_status, 'diproses'::public.reservation_status, 'diverifikasi'::public.reservation_status, 'disetujui'::public.reservation_status]));


--
-- Name: v_available_rooms; Type: VIEW; Schema: public; Owner: -
--

CREATE VIEW public.v_available_rooms AS
 SELECT id,
    room_name,
    room_code,
    room_type,
    floor,
    building,
    location,
    capacity_min,
    capacity_default,
    capacity_max,
    requires_lab_permit,
    notes,
    description
   FROM public.rooms r
  WHERE ((is_active = true) AND (status = 'aktif'::public.room_status));


--
-- Name: v_room_daily_usage; Type: VIEW; Schema: public; Owner: -
--

CREATE VIEW public.v_room_daily_usage AS
 SELECT room_id,
    reservation_date,
    (sum((EXTRACT(epoch FROM (end_time - start_time)) / (3600)::numeric)))::numeric(10,2) AS total_hours_used,
    ((12.0 - sum((EXTRACT(epoch FROM (end_time - start_time)) / (3600)::numeric))))::numeric(10,2) AS free_hours
   FROM public.reservations
  WHERE (status = ANY (ARRAY['diajukan'::public.reservation_status, 'diproses'::public.reservation_status, 'diverifikasi'::public.reservation_status, 'disetujui'::public.reservation_status]))
  GROUP BY room_id, reservation_date;


--
-- Name: roles id; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.roles ALTER COLUMN id SET DEFAULT nextval('public.roles_id_seq'::regclass);


--
-- Name: saw_criteria id; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.saw_criteria ALTER COLUMN id SET DEFAULT nextval('public.saw_criteria_id_seq'::regclass);


--
-- Name: __EFMigrationsHistory PK___EFMigrationsHistory; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public."__EFMigrationsHistory"
    ADD CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId");


--
-- Name: approvals approvals_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.approvals
    ADD CONSTRAINT approvals_pkey PRIMARY KEY (id);


--
-- Name: reservations reservations_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.reservations
    ADD CONSTRAINT reservations_pkey PRIMARY KEY (id);


--
-- Name: roles roles_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.roles
    ADD CONSTRAINT roles_pkey PRIMARY KEY (id);


--
-- Name: roles roles_role_name_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.roles
    ADD CONSTRAINT roles_role_name_key UNIQUE (role_name);


--
-- Name: rooms rooms_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.rooms
    ADD CONSTRAINT rooms_pkey PRIMARY KEY (id);


--
-- Name: rooms rooms_room_name_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.rooms
    ADD CONSTRAINT rooms_room_name_key UNIQUE (room_name);


--
-- Name: saw_criteria saw_criteria_name_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.saw_criteria
    ADD CONSTRAINT saw_criteria_name_key UNIQUE (name);


--
-- Name: saw_criteria saw_criteria_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.saw_criteria
    ADD CONSTRAINT saw_criteria_pkey PRIMARY KEY (id);


--
-- Name: saw_scores saw_scores_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.saw_scores
    ADD CONSTRAINT saw_scores_pkey PRIMARY KEY (room_id, criteria_id);


--
-- Name: schedules schedules_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.schedules
    ADD CONSTRAINT schedules_pkey PRIMARY KEY (id);


--
-- Name: sessions sessions_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.sessions
    ADD CONSTRAINT sessions_pkey PRIMARY KEY (id);


--
-- Name: sessions sessions_token_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.sessions
    ADD CONSTRAINT sessions_token_key UNIQUE (token);


--
-- Name: users users_email_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.users
    ADD CONSTRAINT users_email_key UNIQUE (email);


--
-- Name: users users_nim_unique; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.users
    ADD CONSTRAINT users_nim_unique UNIQUE (nim);


--
-- Name: users users_nip_unique; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.users
    ADD CONSTRAINT users_nip_unique UNIQUE (nip);


--
-- Name: users users_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.users
    ADD CONSTRAINT users_pkey PRIMARY KEY (id);


--
-- Name: users users_username_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.users
    ADD CONSTRAINT users_username_key UNIQUE (username);


--
-- Name: idx_approval_approver; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_approval_approver ON public.approvals USING btree (approver_id);


--
-- Name: idx_approval_res; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_approval_res ON public.approvals USING btree (reservation_id);


--
-- Name: idx_res_collision; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_res_collision ON public.reservations USING btree (room_id, reservation_date, start_time, end_time);


--
-- Name: idx_res_date; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_res_date ON public.reservations USING btree (reservation_date);


--
-- Name: idx_res_group; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_res_group ON public.reservations USING btree (group_id) WHERE (group_id IS NOT NULL);


--
-- Name: idx_res_room; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_res_room ON public.reservations USING btree (room_id);


--
-- Name: idx_res_status; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_res_status ON public.reservations USING btree (status);


--
-- Name: idx_res_user; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_res_user ON public.reservations USING btree (user_id);


--
-- Name: idx_schedule_room_date; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_schedule_room_date ON public.schedules USING btree (room_id, slot_date);


--
-- Name: idx_sessions_user; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_sessions_user ON public.sessions USING btree (user_id);


--
-- Name: idx_users_role; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_users_role ON public.users USING btree (role_id);


--
-- Name: approvals approvals_approver_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.approvals
    ADD CONSTRAINT approvals_approver_id_fkey FOREIGN KEY (approver_id) REFERENCES public.users(id);


--
-- Name: approvals approvals_reservation_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.approvals
    ADD CONSTRAINT approvals_reservation_id_fkey FOREIGN KEY (reservation_id) REFERENCES public.reservations(id) ON DELETE CASCADE;


--
-- Name: reservations reservations_room_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.reservations
    ADD CONSTRAINT reservations_room_id_fkey FOREIGN KEY (room_id) REFERENCES public.rooms(id);


--
-- Name: reservations reservations_user_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.reservations
    ADD CONSTRAINT reservations_user_id_fkey FOREIGN KEY (user_id) REFERENCES public.users(id);


--
-- Name: saw_scores saw_scores_criteria_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.saw_scores
    ADD CONSTRAINT saw_scores_criteria_id_fkey FOREIGN KEY (criteria_id) REFERENCES public.saw_criteria(id) ON DELETE CASCADE;


--
-- Name: saw_scores saw_scores_reservation_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.saw_scores
    ADD CONSTRAINT saw_scores_reservation_id_fkey FOREIGN KEY (reservation_id) REFERENCES public.reservations(id) ON DELETE SET NULL;


--
-- Name: saw_scores saw_scores_room_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.saw_scores
    ADD CONSTRAINT saw_scores_room_id_fkey FOREIGN KEY (room_id) REFERENCES public.rooms(id) ON DELETE CASCADE;


--
-- Name: schedules schedules_reservation_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.schedules
    ADD CONSTRAINT schedules_reservation_id_fkey FOREIGN KEY (reservation_id) REFERENCES public.reservations(id) ON DELETE SET NULL;


--
-- Name: schedules schedules_room_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.schedules
    ADD CONSTRAINT schedules_room_id_fkey FOREIGN KEY (room_id) REFERENCES public.rooms(id) ON DELETE CASCADE;


--
-- Name: sessions sessions_user_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.sessions
    ADD CONSTRAINT sessions_user_id_fkey FOREIGN KEY (user_id) REFERENCES public.users(id) ON DELETE CASCADE;


--
-- Name: users users_role_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.users
    ADD CONSTRAINT users_role_id_fkey FOREIGN KEY (role_id) REFERENCES public.roles(id);


--
-- PostgreSQL database dump complete
--

