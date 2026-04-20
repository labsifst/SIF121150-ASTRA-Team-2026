from fastapi import FastAPI
import joblib
import pandas as pd

app = FastAPI()

# load model sekali saja (penting!)
model = joblib.load("collision_model.joblib")

@app.get("/")
def home():
    return {"status": "API is running"}

@app.post("/predict")
def predict(data: dict):
    try:
        # ubah ke DataFrame (sesuaikan dengan training kamu)
        df = pd.DataFrame([data])

        prediction = model.predict(df)

        return {
            "prediction": prediction.tolist()
        }
    except Exception as e:
        return {"error": str(e)}