from __future__ import annotations

from datetime import datetime
from math import isnan
from pathlib import Path
from typing import Optional

import joblib
import pandas as pd
from fastapi import FastAPI
from pydantic import BaseModel, Field

BASE_DIR = Path(__file__).resolve().parent

app = FastAPI(title="ASTRA Model API", version="2.0.0")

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


def _normalize_key(value: Optional[str]) -> str:
    return " ".join((value or "").strip().lower().split())


def _to_minutes(value: str) -> int:
    raw = (value or "").strip().replace(".", ":")
    parts = raw.split(":")
    hour = int(float(parts[0]))
    minute = int(float(parts[1])) if len(parts) > 1 else 0
    return (hour * 60) + minute


def _to_csharp_day_of_week(date_text: str) -> int:
    # Python weekday(): Monday=0 ... Sunday=6
    # C# DayOfWeek   : Sunday=0 ... Saturday=6
    return (datetime.strptime(date_text, "%Y-%m-%d").weekday() + 1) % 7


def _clean_float(value: object, default: float = 0.0) -> float:
    if value is None:
        return default

    try:
        number = float(value)
    except (TypeError, ValueError):
        return default

    if isnan(number):
        return default

    return number


def _canonical_room_name(room_name: Optional[str]) -> Optional[str]:
    if not room_name:
        return None

    raw = " ".join(room_name.strip().split())
    key = _normalize_key(raw)

    if raw in SAW_ROOM_LIST:
        return raw

    direct_lookup = { _normalize_key(name): name for name in SAW_ROOM_LIST }
    if key in direct_lookup:
        return direct_lookup[key]

    if key.startswith("ruang "):
        code = raw[6:].strip()
        alias = f"R. {code}"
        if _normalize_key(alias) in direct_lookup:
            return direct_lookup[_normalize_key(alias)]

    studio_aliases = {
        "studio ta lantai 5 utara": "Studio TA Lantai 5 (Utara)",
        "studio ta lantai 3 utara": "Studio TA Lantai 3 (Utara)",
        "studio ta lantai 2 utara": "Studio TA Lantai 2 (Utara)",
    }

    if key in studio_aliases:
        alias = studio_aliases[key]
        if alias in SAW_ROOM_LIST:
            return alias

    return None


def _build_collision_features(start_a: int, end_a: int, start_b: int, end_b: int, day_of_week: int) -> dict:
    return {
        "start_diff_min": abs(start_a - start_b),
        "b_starts_inside_a": 1 if start_b >= start_a and start_b < end_a else 0,
        "a_starts_inside_b": 1 if start_a >= start_b and start_a < end_b else 0,
        "time_gap_min": max(0, max(start_a, start_b) - min(end_a, end_b)),
        "duration_a": end_a - start_a,
        "duration_b": end_b - start_b,
        "total_duration": (end_a - start_a) + (end_b - start_b),
        "earlier_start": min(start_a, start_b),
        "later_end": max(end_a, end_b),
        "span_min": max(end_a, end_b) - min(start_a, start_b),
        "day_of_week": day_of_week,
    }


def _predict_collision_summary(event_date: str, start_time: str, end_time: str, schedules: list) -> dict:
    if not schedules:
        return {
            "hasCollision": False,
            "maxProbability": 0.0,
            "checkedScheduleCount": 0,
            "conflictRoomName": None,
            "conflictStartTime": None,
            "conflictEndTime": None,
            "message": "Belum ada jadwal existing untuk ruangan yang dipilih."
        }

    start_a = _to_minutes(start_time)
    end_a = _to_minutes(end_time)
    day_of_week = _to_csharp_day_of_week(event_date)

    rows = []
    overlaps = []

    for schedule in schedules:
        start_b = _to_minutes(schedule.startTime)
        end_b = _to_minutes(schedule.endTime)
        rows.append(_build_collision_features(start_a, end_a, start_b, end_b, day_of_week))
        overlaps.append(start_a < end_b and end_a > start_b)

    df = pd.DataFrame(rows, columns=COLLISION_FEATURES)
    prediction_input = df[COLLISION_FEATURES].to_numpy()
    predictions = collision_model.predict(prediction_input)

    if hasattr(collision_model, "predict_proba"):
        probabilities = collision_model.predict_proba(prediction_input)[:, 1]
    else:
        probabilities = predictions.astype(float)

    best_index = int(probabilities.argmax()) if len(probabilities) else 0
    predicted_collision = bool(any(int(pred) == 1 for pred in predictions) or any(overlaps))

    best_schedule = schedules[best_index]

    if predicted_collision:
        message = (
            f"Model collision mendeteksi potensi bentrok dengan slot "
            f"{best_schedule.startTime}-{best_schedule.endTime}."
        )
    else:
        message = "Model collision tidak menemukan bentrok pada ruangan yang dipilih."

    return {
        "hasCollision": predicted_collision,
        "maxProbability": round(float(probabilities[best_index]), 4) if len(probabilities) else 0.0,
        "checkedScheduleCount": len(schedules),
        "conflictRoomName": best_schedule.roomName,
        "conflictStartTime": best_schedule.startTime,
        "conflictEndTime": best_schedule.endTime,
        "message": message
    }


def _compute_capacity_score(participants: int, capacity_limit: int) -> float:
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
    selected_canonical = _canonical_room_name(selected_room_name)
    request_start = _to_minutes(start_time)
    request_end = _to_minutes(end_time)

    recommendations = []

    for room in candidate_rooms:
        if not room.isActive:
            continue

        canonical_name = _canonical_room_name(room.roomName)
        if canonical_name is None:
            continue

        if selected_canonical and canonical_name == selected_canonical:
            continue

        start_limit = _to_minutes(SAW_START_MAP.get(canonical_name, "06:00"))
        end_limit = _to_minutes(SAW_END_MAP.get(canonical_name, "17:00"))
        operating_hours_valid = request_start >= start_limit and request_end <= end_limit

        availability_score = 1.0 if room.isAvailable and operating_hours_valid else 0.0
        capacity_limit = int(SAW_CAPACITY_MAP.get(canonical_name, room.capacityMax or room.capacityDefault or 0) or 0)
        capacity_score = _compute_capacity_score(participants, capacity_limit)
        feasibility_score = _clean_float(SAW_FEASIBILITY_MAP.get(canonical_name), 1.0)
        acceptance_rate = _clean_float(SAW_ACCEPTANCE_MAP.get(canonical_name), 0.0)

        final_score = (
            _clean_float(SAW_WEIGHTS.get("availability_score")) * availability_score +
            _clean_float(SAW_WEIGHTS.get("kapasitas_score")) * capacity_score +
            _clean_float(SAW_WEIGHTS.get("kelayakan_score")) * feasibility_score +
            _clean_float(SAW_WEIGHTS.get("acceptance_rate")) * acceptance_rate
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
        message = "Model SAW berhasil menghitung 3 rekomendasi terbaik."
        recommended_room_name = top_three[0]["roomName"]
    else:
        message = "Model SAW belum menemukan kandidat ruangan yang cocok."
        recommended_room_name = None

    return {
        "message": message,
        "recommendedRoomName": recommended_room_name,
        "recommendations": top_three,
    }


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
    existingSchedules: list[ScheduleItem] = Field(default_factory=list)
    candidateRooms: list[CandidateRoom] = Field(default_factory=list)


@app.get("/")
def home():
    return {
        "status": "API is running",
        "collisionModelLoaded": True,
        "sawModelLoaded": True,
        "sawRoomCount": len(SAW_ROOM_LIST),
    }


@app.post("/predict")
def predict_collision_only(data: dict):
    try:
        df = pd.DataFrame([data], columns=COLLISION_FEATURES).fillna(0)
        prediction_input = df[COLLISION_FEATURES].to_numpy()
        prediction = collision_model.predict(prediction_input)

        response = {
            "prediction": prediction.tolist()
        }

        if hasattr(collision_model, "predict_proba"):
            response["probability"] = collision_model.predict_proba(prediction_input)[:, 1].round(4).tolist()

        return response
    except Exception as exc:
        return {"error": str(exc)}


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

if __name__ == "__main__":
    import uvicorn
    uvicorn.run("main:app", host="127.0.0.1", port=8000, reload=True)

ScheduleItem.model_rebuild()
CandidateRoom.model_rebuild()
RoomCheckRequest.model_rebuild()
