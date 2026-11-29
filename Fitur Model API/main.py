
from __future__ import annotations

from datetime import datetime
from math import isnan
from pathlib import Path
from typing import Optional

import json
import numpy as np
import joblib
import pandas as pd

from fastapi import FastAPI, HTTPException
from pydantic import BaseModel, Field


# ================================================================
# ASTRA MODEL API CONFIGURATION
# ================================================================

BASE_DIR = Path(__file__).resolve().parent

app = FastAPI(
    title="ASTRA Model API",
    description="Collision Detection, SAW Recommendation, and RankNet",
    version="2.0.1",
)

RANKNET_MODEL_PATH = BASE_DIR / "ranknet_model.json"


# ================================================================
# LOAD EXISTING MODELS
# ================================================================

collision_model = joblib.load(BASE_DIR / "collision_model.joblib")
saw_bundle = joblib.load(BASE_DIR / "saw_model.joblib")

SAW_WEIGHTS = saw_bundle.get("weights", {})
SAW_ROOM_LIST = saw_bundle.get("room_list", [])
SAW_ACCEPTANCE_MAP = saw_bundle.get("acceptance_rate_map", {})
SAW_FEASIBILITY_MAP = saw_bundle.get("kelayakan_map", {})
SAW_CAPACITY_MAP = saw_bundle.get("kapasitas_map", {})
SAW_START_MAP = saw_bundle.get("jam_mulai_map", {})
SAW_END_MAP = saw_bundle.get("jam_selesai_map", {})

COLLISION_FEATURES = [
    "start_diff_min",
    "b_starts_inside_a",
    "a_starts_inside_b",
    "time_gap_min",
    "duration_a",
    "duration_b",
    "total_duration",
    "earlier_start",
    "later_end",
    "span_min",
    "day_of_week",
]


# ================================================================
# HEALTH CHECK
# ================================================================

@app.get("/health")
def health_check():
    return {
        "status": "healthy",
        "service": "ASTRA Model API",
        "version": app.version,
        "collisionModelLoaded": collision_model is not None,
        "sawModelLoaded": saw_bundle is not None,
        "ranknetModelLoaded": ranknet_model is not None,
    }


@app.get("/")
def home():
    return {
        "status": "API is running",
        "collisionModelLoaded": True,
        "sawModelLoaded": True,
        "sawRoomCount": len(SAW_ROOM_LIST),
        "ranknetModelLoaded": True,
        "ranknetEndpoints": ["/rank", "/rank-train"],
        "healthEndpoint": "/health",
    }


# ================================================================
# GENERAL UTILITIES
# ================================================================

def _normalize_key(value: Optional[str]) -> str:
    return " ".join((value or "").strip().lower().split())


def _to_minutes(value: str) -> int:
    raw = (value or "").strip().replace(".", ":")
    parts = raw.split(":")

    hour = int(float(parts[0]))
    minute = int(float(parts[1])) if len(parts) > 1 else 0

    if not 0 <= hour <= 23 or not 0 <= minute <= 59:
        raise ValueError(f"Format waktu tidak valid: {value}")

    return hour * 60 + minute


def _to_csharp_day_of_week(date_text: str) -> int:
    return (
        datetime.strptime(date_text, "%Y-%m-%d").weekday() + 1
    ) % 7


def _clean_float(value: object, default: float = 0.0) -> float:
    if value is None:
        return default

    try:
        number = float(value)
    except (TypeError, ValueError):
        return default

    if not np.isfinite(number):
        return default

    return number


def _canonical_room_name(
    room_name: Optional[str],
) -> Optional[str]:

    if not room_name:
        return None

    raw = " ".join(room_name.strip().split())
    key = _normalize_key(raw)

    if raw in SAW_ROOM_LIST:
        return raw

    direct_lookup = {
        _normalize_key(name): name
        for name in SAW_ROOM_LIST
    }

    if key in direct_lookup:
        return direct_lookup[key]

    if key.startswith("ruang "):
        code = raw[6:].strip()
        alias = f"R. {code}"

        if _normalize_key(alias) in direct_lookup:
            return direct_lookup[_normalize_key(alias)]

    studio_aliases = {
        "studio ta lantai 5 utara":
            "Studio TA Lantai 5 (Utara)",
        "studio ta lantai 3 utara":
            "Studio TA Lantai 3 (Utara)",
        "studio ta lantai 2 utara":
            "Studio TA Lantai 2 (Utara)",
    }

    if key in studio_aliases:
        alias = studio_aliases[key]

        if alias in SAW_ROOM_LIST:
            return alias

    return None


# ================================================================
# COLLISION DETECTION
# ================================================================

def _build_collision_features(
    start_a: int,
    end_a: int,
    start_b: int,
    end_b: int,
    day_of_week: int,
) -> dict:

    return {
        "start_diff_min": abs(start_a - start_b),
        "b_starts_inside_a":
            int(start_b >= start_a and start_b < end_a),
        "a_starts_inside_b":
            int(start_a >= start_b and start_a < end_b),
        "time_gap_min":
            max(0, max(start_a, start_b) - min(end_a, end_b)),
        "duration_a": end_a - start_a,
        "duration_b": end_b - start_b,
        "total_duration":
            (end_a - start_a) + (end_b - start_b),
        "earlier_start": min(start_a, start_b),
        "later_end": max(end_a, end_b),
        "span_min": max(end_a, end_b) - min(start_a, start_b),
        "day_of_week": day_of_week,
    }


def _predict_collision_summary(
    event_date: str,
    start_time: str,
    end_time: str,
    schedules: list,
) -> dict:

    if not schedules:
        return {
            "hasCollision": False,
            "maxProbability": 0.0,
            "checkedScheduleCount": 0,
            "conflictRoomName": None,
            "conflictStartTime": None,
            "conflictEndTime": None,
            "message":
                "Belum ada jadwal existing untuk ruangan yang dipilih.",
        }

    start_a = _to_minutes(start_time)
    end_a = _to_minutes(end_time)

    if end_a <= start_a:
        raise ValueError("Waktu selesai harus setelah waktu mulai.")

    day_of_week = _to_csharp_day_of_week(event_date)

    rows = []
    overlaps = []

    for schedule in schedules:
        start_b = _to_minutes(schedule.startTime)
        end_b = _to_minutes(schedule.endTime)

        if end_b <= start_b:
            raise ValueError("Jadwal existing memiliki waktu tidak valid.")

        rows.append(
            _build_collision_features(
                start_a,
                end_a,
                start_b,
                end_b,
                day_of_week,
            )
        )

        overlaps.append(
            start_a < end_b and end_a > start_b
        )

    df = pd.DataFrame(rows, columns=COLLISION_FEATURES)

    prediction_input = df[COLLISION_FEATURES].to_numpy()

    predictions = collision_model.predict(prediction_input)

    if hasattr(collision_model, "predict_proba"):
        probabilities = collision_model.predict_proba(
            prediction_input
        )[:, 1]
    else:
        probabilities = predictions.astype(float)

    best_index = int(probabilities.argmax())

    predicted_collision = bool(
        any(int(pred) == 1 for pred in predictions)
        or any(overlaps)
    )

    best_schedule = schedules[best_index]

    if predicted_collision:
        message = (
            "Model collision mendeteksi potensi bentrok "
            f"dengan slot {best_schedule.startTime}-"
            f"{best_schedule.endTime}."
        )
    else:
        message = (
            "Model collision tidak menemukan bentrok "
            "pada ruangan yang dipilih."
        )

    return {
        "hasCollision": predicted_collision,
        "maxProbability": round(
            float(probabilities[best_index]), 4
        ),
        "checkedScheduleCount": len(schedules),
        "conflictRoomName": best_schedule.roomName,
        "conflictStartTime": best_schedule.startTime,
        "conflictEndTime": best_schedule.endTime,
        "message": message,
    }


# ================================================================
# SAW ROOM RECOMMENDATION
# ================================================================

def _compute_capacity_score(
    participants: int,
    capacity_limit: int,
) -> float:

    if capacity_limit <= 0:
        return 0.0

    if participants <= 0:
        return 1.0

    if participants > capacity_limit:
        return 0.0

    return round(participants / capacity_limit, 6)


def _predict_saw_summary(
    participants: int,
    start_time: str,
    end_time: str,
    selected_room_name: Optional[str],
    candidate_rooms: list,
) -> dict:

    selected_canonical = _canonical_room_name(
        selected_room_name
    )

    request_start = _to_minutes(start_time)
    request_end = _to_minutes(end_time)

    if request_end <= request_start:
        raise ValueError("Waktu selesai harus setelah waktu mulai.")

    recommendations = []

    for room in candidate_rooms:

        if not room.isActive:
            continue

        canonical_name = _canonical_room_name(room.roomName)

        if canonical_name is None:
            continue

        if selected_canonical and canonical_name == selected_canonical:
            continue

        start_limit = _to_minutes(
            SAW_START_MAP.get(canonical_name, "06:00")
        )

        end_limit = _to_minutes(
            SAW_END_MAP.get(canonical_name, "17:00")
        )

        operating_hours_valid = (
            request_start >= start_limit
            and request_end <= end_limit
        )

        availability_score = (
            1.0
            if room.isAvailable and operating_hours_valid
            else 0.0
        )

        capacity_limit = int(
            SAW_CAPACITY_MAP.get(
                canonical_name,
                room.capacityMax or room.capacityDefault or 0,
            ) or 0
        )

        capacity_score = _compute_capacity_score(
            participants,
            capacity_limit,
        )

        feasibility_score = _clean_float(
            SAW_FEASIBILITY_MAP.get(canonical_name),
            1.0,
        )

        acceptance_rate = _clean_float(
            SAW_ACCEPTANCE_MAP.get(canonical_name),
            0.0,
        )

        final_score = (
            _clean_float(
                SAW_WEIGHTS.get("availability_score")
            ) * availability_score
            + _clean_float(
                SAW_WEIGHTS.get("kapasitas_score")
            ) * capacity_score
            + _clean_float(
                SAW_WEIGHTS.get("kelayakan_score")
            ) * feasibility_score
            + _clean_float(
                SAW_WEIGHTS.get("acceptance_rate")
            ) * acceptance_rate
        )

        recommendations.append({
            "roomName": room.roomName,
            "canonicalRoomName": canonical_name,
            "finalScore": round(final_score * 100, 2),
            "availabilityScore": round(availability_score, 4),
            "capacityScore": round(capacity_score, 4),
            "feasibilityScore": round(feasibility_score, 4),
            "acceptanceRate": round(acceptance_rate, 4),
            "isAvailable": room.isAvailable,
            "operatingHoursValid": operating_hours_valid,
            "requiresLabPermit": room.requiresLabPermit,
        })

    recommendations.sort(
        key=lambda item: (
            item["finalScore"],
            item["availabilityScore"],
            item["capacityScore"],
            item["feasibilityScore"],
        ),
        reverse=True,
    )

    top_three = recommendations[:3]

    if top_three:
        message = (
            "Model SAW berhasil menghitung 3 rekomendasi terbaik."
        )
        recommended_room_name = top_three[0]["roomName"]
    else:
        message = (
            "Model SAW belum menemukan kandidat ruangan yang cocok."
        )
        recommended_room_name = None

    return {
        "message": message,
        "recommendedRoomName": recommended_room_name,
        "recommendations": top_three,
    }


# ================================================================
# REQUEST SCHEMAS
# ================================================================

class ScheduleItem(BaseModel):
    roomName: Optional[str] = None
    startTime: str
    endTime: str


class CandidateRoom(BaseModel):
    roomId: str
    roomName: str
    capacityDefault: int = 0
    capacityMax: int = 0
    requiresLabPermit: bool = False
    isAvailable: bool = True
    isActive: bool = True


class RoomCheckRequest(BaseModel):
    eventDate: str
    startTime: str
    endTime: str
    participants: int = 0
    selectedRoomName: Optional[str] = None
    existingSchedules: list[ScheduleItem] = Field(
        default_factory=list
    )
    candidateRooms: list[CandidateRoom] = Field(
        default_factory=list
    )


# ================================================================
# COLLISION API ENDPOINTS
# ================================================================

@app.post("/predict")
def predict_collision_only(data: dict):

    try:
        df = pd.DataFrame(
            [data],
            columns=COLLISION_FEATURES,
        ).fillna(0)

        prediction_input = df[
            COLLISION_FEATURES
        ].to_numpy()

        prediction = collision_model.predict(
            prediction_input
        )

        response = {
            "prediction": prediction.tolist()
        }

        if hasattr(collision_model, "predict_proba"):
            response["probability"] = (
                collision_model.predict_proba(
                    prediction_input
                )[:, 1].round(4).tolist()
            )

        return response

    except Exception as exc:
        raise HTTPException(
            status_code=400,
            detail=str(exc),
        )


@app.post("/predict-room-check")
def predict_room_check(payload: RoomCheckRequest):

    try:
        collision_summary = _predict_collision_summary(
            payload.eventDate,
            payload.startTime,
            payload.endTime,
            payload.existingSchedules,
        )

        saw_summary = _predict_saw_summary(
            payload.participants,
            payload.startTime,
            payload.endTime,
            payload.selectedRoomName,
            payload.candidateRooms,
        )

        return {
            "success": True,
            "message": "Collision dan SAW berhasil diproses.",
            "collision": collision_summary,
            "saw": saw_summary,
        }

    except Exception as exc:
        return {
            "success": False,
            "message": str(exc),
            "collision": {
                "hasCollision": False,
                "maxProbability": 0.0,
                "checkedScheduleCount": 0,
                "conflictRoomName": None,
                "conflictStartTime": None,
                "conflictEndTime": None,
                "message": str(exc),
            },
            "saw": {
                "message": str(exc),
                "recommendedRoomName": None,
                "recommendations": [],
            },
        }


# ================================================================
# RANKNET CONFIGURATION
# ================================================================

JABATAN_CONFIG: dict[str, list[int | float]] = {
    "wadek":      [1.0, 1, 0, 0, 0, 0, 0],
    "kaprodi":    [1.0, 1, 0, 0, 0, 0, 0],
    "dosen":      [0.8, 0, 1, 0, 0, 0, 0],
    "sema":       [0.65, 0, 0, 1, 0, 0, 0],
    "dema":       [0.5, 0, 0, 0, 1, 0, 0],
    "hima":       [0.3, 0, 0, 0, 0, 1, 0],
    "ukm":        [0.3, 0, 0, 0, 0, 1, 0],
    "ukk":        [0.3, 0, 0, 0, 0, 1, 0],
    "individu":   [0.1, 0, 0, 0, 0, 0, 1],
    "mahasiswa":  [0.1, 0, 0, 0, 0, 0, 1],
}

TIER_LABEL = {
    "wadek": "Tinggi",
    "kaprodi": "Tinggi",
    "dosen": "Tinggi",
    "sema": "Menengah",
    "dema": "Menengah",
    "hima": "Rendah",
    "ukm": "Rendah",
    "ukk": "Rendah",
    "individu": "Rendah",
    "mahasiswa": "Rendah",
}

RANKNET_INPUT_DIM = 7
RANKNET_HIDDEN_DIM = 10


def _encode(jabatan: str) -> np.ndarray:
    return np.array(
        JABATAN_CONFIG.get(
            jabatan.lower().strip(),
            [0.1, 0, 0, 0, 0, 0, 1],
        ),
        dtype=np.float32,
    )


# ================================================================
# RANKNET MODEL
# ================================================================

class _RankNet:

    def __init__(
        self,
        input_dim=RANKNET_INPUT_DIM,
        hidden_dim=RANKNET_HIDDEN_DIM,
        lr=0.05,
        seed=42,
    ):

        rng = np.random.default_rng(seed)

        self.W1 = rng.normal(
            0, 0.5, (input_dim, hidden_dim)
        ).astype(np.float32)

        self.b1 = np.zeros(
            hidden_dim,
            dtype=np.float32,
        )

        self.W2 = rng.normal(
            0, 0.5, (hidden_dim, 1)
        ).astype(np.float32)

        self.b2 = np.zeros(
            1,
            dtype=np.float32,
        )

        self.lr = lr

    def _forward(self, x):

        h = np.maximum(
            0,
            x @ self.W1 + self.b1,
        )

        s = (
            h @ self.W2 + self.b2
        ).squeeze()

        return s, h

    def score(self, x) -> float:

        s, _ = self._forward(x)

        return float(s)

    @staticmethod
    def _sigmoid(z):

        return 1.0 / (
            1.0 + np.exp(-np.clip(z, -20, 20))
        )

    def _train_pair(self, xi, xj, label):

        si, hi = self._forward(xi)
        sj, hj = self._forward(xj)

        probability = self._sigmoid(
            float(si - sj)
        )

        gradient = probability - label

        self.W2 -= self.lr * (
            gradient * hi[:, None]
            - gradient * hj[:, None]
        )

        self.b2 -= self.lr * np.array([
            2 * gradient
        ])

        dhi = (
            gradient * self.W2.squeeze()
        ) * (hi > 0)

        dhj = (
            -gradient * self.W2.squeeze()
        ) * (hj > 0)

        self.W1 -= self.lr * (
            xi[:, None] * dhi[None, :]
            + xj[:, None] * dhj[None, :]
        )

        self.b1 -= self.lr * (
            dhi + dhj
        )

    def fit(self, data, epochs=300):

        d = list(data)

        for _ in range(epochs):

            np.random.shuffle(d)

            for item in d:

                xi = _encode(item["jabatan_i"])
                xj = _encode(item["jabatan_j"])

                self._train_pair(
                    xi,
                    xj,
                    item["label"],
                )

    def save(self, path):

        with open(path, "w", encoding="utf-8") as f:

            json.dump(
                {
                    "W1": self.W1.tolist(),
                    "b1": self.b1.tolist(),
                    "W2": self.W2.tolist(),
                    "b2": self.b2.tolist(),
                },
                f,
            )

    def load(self, path):

        with open(path, encoding="utf-8") as f:
            bundle = json.load(f)

        W1 = np.array(bundle["W1"], dtype=np.float32)
        b1 = np.array(bundle["b1"], dtype=np.float32)
        W2 = np.array(bundle["W2"], dtype=np.float32)
        b2 = np.array(bundle["b2"], dtype=np.float32)

        if (
            W1.shape != (RANKNET_INPUT_DIM, RANKNET_HIDDEN_DIM)
            or b1.shape != (RANKNET_HIDDEN_DIM,)
            or W2.shape != (RANKNET_HIDDEN_DIM, 1)
            or b2.shape != (1,)
        ):
            raise ValueError("Dimensi model RankNet tidak valid.")

        self.W1 = W1
        self.b1 = b1
        self.W2 = W2
        self.b2 = b2


# ================================================================
# RANKNET DEFAULT TRAINING DATA
# ================================================================

_DATA_TRAINING_DEFAULT = [

    {"jabatan_i": "wadek", "jabatan_j": "dosen", "label": 1.0},
    {"jabatan_i": "wadek", "jabatan_j": "sema", "label": 1.0},
    {"jabatan_i": "wadek", "jabatan_j": "dema", "label": 1.0},
    {"jabatan_i": "wadek", "jabatan_j": "hima", "label": 1.0},
    {"jabatan_i": "wadek", "jabatan_j": "individu", "label": 1.0},

    {"jabatan_i": "kaprodi", "jabatan_j": "dosen", "label": 1.0},
    {"jabatan_i": "kaprodi", "jabatan_j": "sema", "label": 1.0},
    {"jabatan_i": "kaprodi", "jabatan_j": "hima", "label": 1.0},
    {"jabatan_i": "kaprodi", "jabatan_j": "individu", "label": 1.0},

    {"jabatan_i": "wadek", "jabatan_j": "kaprodi", "label": 0.5},
    {"jabatan_i": "kaprodi", "jabatan_j": "wadek", "label": 0.5},

    {"jabatan_i": "dosen", "jabatan_j": "sema", "label": 1.0},
    {"jabatan_i": "dosen", "jabatan_j": "dema", "label": 1.0},
    {"jabatan_i": "dosen", "jabatan_j": "hima", "label": 1.0},
    {"jabatan_i": "dosen", "jabatan_j": "ukm", "label": 1.0},
    {"jabatan_i": "dosen", "jabatan_j": "individu", "label": 1.0},

    {"jabatan_i": "sema", "jabatan_j": "dema", "label": 1.0},
    {"jabatan_i": "sema", "jabatan_j": "hima", "label": 1.0},
    {"jabatan_i": "sema", "jabatan_j": "ukm", "label": 1.0},
    {"jabatan_i": "sema", "jabatan_j": "ukk", "label": 1.0},
    {"jabatan_i": "sema", "jabatan_j": "individu", "label": 1.0},

    {"jabatan_i": "dema", "jabatan_j": "hima", "label": 1.0},
    {"jabatan_i": "dema", "jabatan_j": "ukm", "label": 1.0},
    {"jabatan_i": "dema", "jabatan_j": "ukk", "label": 1.0},
    {"jabatan_i": "dema", "jabatan_j": "individu", "label": 1.0},

    {"jabatan_i": "hima", "jabatan_j": "ukm", "label": 0.5},
    {"jabatan_i": "hima", "jabatan_j": "ukk", "label": 0.5},
    {"jabatan_i": "ukm", "jabatan_j": "ukk", "label": 0.5},
    {"jabatan_i": "ukm", "jabatan_j": "hima", "label": 0.5},
    {"jabatan_i": "ukk", "jabatan_j": "hima", "label": 0.5},

    {"jabatan_i": "hima", "jabatan_j": "individu", "label": 1.0},
    {"jabatan_i": "ukm", "jabatan_j": "individu", "label": 1.0},

    {"jabatan_i": "dosen", "jabatan_j": "wadek", "label": 0.0},
    {"jabatan_i": "sema", "jabatan_j": "dosen", "label": 0.0},
    {"jabatan_i": "dema", "jabatan_j": "sema", "label": 0.0},
    {"jabatan_i": "hima", "jabatan_j": "dema", "label": 0.0},
    {"jabatan_i": "individu", "jabatan_j": "hima", "label": 0.0},
    {"jabatan_i": "individu", "jabatan_j": "wadek", "label": 0.0},
]


# ================================================================
# LOAD / INITIALIZE RANKNET
# ================================================================

ranknet_model = _RankNet()

if RANKNET_MODEL_PATH.exists():

    ranknet_model.load(RANKNET_MODEL_PATH)

else:

    ranknet_model.fit(
        _DATA_TRAINING_DEFAULT,
        epochs=300,
    )

    ranknet_model.save(RANKNET_MODEL_PATH)


# ================================================================
# RANKNET REQUEST SCHEMAS
# ================================================================

class RankItem(BaseModel):
    id: str
    nama: str
    jabatan: str


class RankRequestBody(BaseModel):
    pengajuan: list[RankItem]


class RankResultItem(BaseModel):
    id: str
    nama: str
    jabatan: str
    skor_ranknet: float
    prioritas: str
    urutan: int


class PasanganTraining(BaseModel):
    jabatan_i: str
    jabatan_j: str
    label: float = Field(ge=0.0, le=1.0)


class TrainRequestBody(BaseModel):
    data: list[PasanganTraining]
    epochs: int = Field(default=300, ge=1, le=10000)


# ================================================================
# RANKNET ENDPOINTS
# ================================================================

@app.post("/rank")
def rank_pengajuan(body: RankRequestBody):

    if not body.pengajuan:

        return {
            "success": False,
            "message": "Daftar pengajuan kosong.",
            "data": [],
        }

    scored = []

    for item in body.pengajuan:

        jab = item.jabatan.lower().strip()

        if jab not in JABATAN_CONFIG:

            return {
                "success": False,
                "message": (
                    f"Jabatan '{item.jabatan}' tidak dikenal."
                ),
                "data": [],
            }

        score = ranknet_model.score(
            _encode(jab)
        )

        scored.append({
            "id": item.id,
            "nama": item.nama,
            "jabatan": item.jabatan,
            "skor_ranknet": round(score, 4),
            "prioritas": TIER_LABEL.get(jab, "Rendah"),
        })

    scored.sort(
        key=lambda item: item["skor_ranknet"],
        reverse=True,
    )

    hasil = [
        dict(**item, urutan=index + 1)
        for index, item in enumerate(scored)
    ]

    return {
        "success": True,
        "data": hasil,
    }


@app.post("/rank-train")
def train_ranknet(body: TrainRequestBody):

    if not body.data:

        return {
            "success": False,
            "message": "Data training kosong.",
        }

    data = [
        {
            "jabatan_i": item.jabatan_i.lower().strip(),
            "jabatan_j": item.jabatan_j.lower().strip(),
            "label": item.label,
        }
        for item in body.data
    ]

    for item in data:

        if (
            item["jabatan_i"] not in JABATAN_CONFIG
            or item["jabatan_j"] not in JABATAN_CONFIG
        ):
            raise HTTPException(
                status_code=400,
                detail="Jabatan training tidak dikenal.",
            )

    ranknet_model.fit(
        data,
        epochs=body.epochs,
    )

    ranknet_model.save(
        RANKNET_MODEL_PATH
    )

    return {
        "success": True,
        "message": (
            f"Training selesai ({body.epochs} epochs). "
            "Model diperbarui."
        ),
    }


# ================================================================
# APPLICATION STARTUP
# ================================================================

if __name__ == "__main__":

    import uvicorn

    uvicorn.run(
        "main:app",
        host="0.0.0.0",
        port=8000,
    )
