import math
import sys
from pathlib import Path

import pandas as pd

REPO = Path(__file__).resolve().parents[2]
PILOT = "P0"


def load(folder: Path, task: str) -> pd.DataFrame:
    frames = [pd.read_csv(f, encoding="utf-8-sig") for f in sorted(folder.glob("*.csv")) if not f.name.startswith("osszesites")]
    frames = [f for f in frames if "task" in f.columns and (f["task"] == task).any()]
    return pd.concat(frames, ignore_index=True) if frames else pd.DataFrame()


def measured(df: pd.DataFrame) -> pd.DataFrame:
    return df[df["practice"].fillna(0) == 0].copy() if "practice" in df.columns else df


def lev(a: str, b: str) -> int:
    prev = list(range(len(b) + 1))
    for i, ca in enumerate(a, 1):
        cur = [i]
        for j, cb in enumerate(b, 1):
            cur.append(min(prev[j] + 1, cur[j - 1] + 1, prev[j - 1] + (ca != cb)))
        prev = cur
    return prev[-1]


def normalize_typed(typed: str, target: str) -> str:
    """A pontozás előtt a gépelt szöveg végéről minden szóköz jellegű karaktert levágunk, és az első betű kis- vagy
    nagybetűs eltérését figyelmen kívül hagyjuk. A mintamondatok nagybetűvel kezdődnek, ezért ez a gyakorlatban a
    kisbetűs kezdést sem számítja hibának; a többi eltérés megmarad."""
    t = typed.rstrip()
    if t and target and t[0] != target[0] and t[0].lower() == target[0].lower():
        t = target[0] + t[1:]
    return t


def text_scores(df: pd.DataFrame) -> pd.DataFrame:
    df = df.copy()
    target = df["target"].astype(str)
    typed = [normalize_typed(t, g) for t, g in zip(df["typed"].fillna("").astype(str), target)]
    df["wpm"] = [(len(t) - 1) / (ms / 1000) * 60 / 5 if len(t) > 1 else 0.0 for t, ms in zip(typed, df["ms"])]
    df["cer"] = [lev(t, g) / len(g) for t, g in zip(typed, target)]
    df["chars"] = [len(t) for t in typed]
    return df


def sentence_times(df: pd.DataFrame) -> pd.DataFrame:
    """A mondatidő az előző Entertől a következő Enterig tart, így az olvasás és az első karakter ideje is benne van.
    Ebből az ötkarakteres szóegységgel számoljuk a szó/perc értéket."""
    df = df.copy()
    df["_t"] = pd.to_datetime(df["time"], utc=True)
    df = df.sort_values(["participant", "_t"])
    prev_t, prev_trial = df.groupby("participant")["_t"].shift(), df.groupby("participant")["trial"].shift()
    ok = prev_trial == df["trial"] - 1
    df["mondatido_s"] = ((df["_t"] - prev_t).dt.total_seconds()).where(ok)
    df["wpm_enter"] = df["chars"] / df["mondatido_s"] * 60 / 5
    return df.drop(columns="_t")


def fitts_sequences(df: pd.DataFrame) -> pd.DataFrame:
    """Az effektív Fitts-értékek a tényleges kattintási eltérésekből készülnek. A mozgástengelyre vetített szórásból
    számoljuk a szélességet, majd az effektív nehézségi indexet és throughputot."""
    df = df[df["practice"] == 0].copy()
    ux, uy = df["to_x"] - df["from_x"], df["to_y"] - df["from_y"]
    a = (ux ** 2 + uy ** 2) ** 0.5
    ux, uy = ux / a, uy / a
    df["dx"] = (df["click_x"] - df["to_x"]) * ux + (df["click_y"] - df["to_y"]) * uy
    dx_start = (df["start_x"] - df["from_x"]) * ux + (df["start_y"] - df["from_y"]) * uy
    df["ae"] = a + df["dx"] - dx_start
    rows = []
    for (p, c, s, A, W), g in df.groupby(["participant", "condition", "seq", "A", "W"]):
        we = 4.133 * g["dx"].std(ddof=1)
        ae = g["ae"].mean()
        ide = math.log2(ae / we + 1)
        mt = g["mt_ms"].mean() / 1000
        rows.append({"participant": p, "condition": c, "seq": s, "A": A, "W": W, "ID": math.log2(A / W + 1),
                     "Ae": ae, "We": we, "IDe": ide, "MT_s": mt, "TPe": ide / mt, "error_pct": 100 * (1 - g["hit"].mean()),
                     "n": len(g)})
    return pd.DataFrame(rows)


def fitts_summary(seq: pd.DataFrame) -> pd.DataFrame:
    return (seq.groupby(["participant", "condition"])
            .agg(TPe=("TPe", "mean"), MT_s=("MT_s", "mean"), error_pct=("error_pct", "mean"), sequences=("seq", "count"))
            .reset_index())


def group_mean(df: pd.DataFrame, by: list[str], cols: list[str]) -> pd.DataFrame:
    d = df[df["participant"] != PILOT]
    if d.empty:
        return pd.DataFrame()
    out = d.groupby(by)[cols].agg(["mean", "std", "count"])
    out.columns = [f"{c}_{s}" for c, s in out.columns]
    return out.reset_index()


def main(folder: Path) -> None:
    out = {}
    fitts = load(folder, "fitts")
    if not fitts.empty:
        seq = fitts_sequences(fitts)
        out["fitts_sorozat"] = seq
        out["fitts"] = fitts_summary(seq)
        out["fitts_csoport"] = group_mean(out["fitts"], ["condition"], ["TPe", "MT_s", "error_pct"])
    text = load(folder, "szovegbevitel")
    if not text.empty:
        text = measured(sentence_times(text_scores(text)))
        out["szoveg"] = text.groupby("participant").agg(wpm=("wpm", "mean"), wpm_enter=("wpm_enter", "mean"),
                                                        mondatido_s=("mondatido_s", "mean"), cer=("cer", "mean"),
                                                        n=("trial", "count")).reset_index()
        out["szoveg_csoport"] = group_mean(out["szoveg"].assign(task="szovegbevitel"), ["task"],
                                           ["wpm", "wpm_enter", "mondatido_s", "cer"])
    quick = measured(load(folder, "gyors_eleres"))
    if not quick.empty:
        quick["s"] = quick["ms"] / 1000
        out["gyors"] = quick.groupby("participant").agg(ido_s=("s", "mean"), siker=("success", "mean"), n=("trial", "count")).reset_index()
        out["gyors_csoport"] = group_mean(out["gyors"].assign(task="gyors_eleres"), ["task"], ["ido_s", "siker"])
    slides = load(folder, "diavaltas")
    if not slides.empty:
        slides["s"] = slides["ms"] / 1000
        slides["folosleges"] = slides["presses"] - slides["optimal"]
        out["dia"] = slides.groupby("participant").agg(ido_s=("s", "mean"), rossz_irany=("wrong", "sum"),
                                                       folosleges=("folosleges", "sum"), n=("trial", "count")).reset_index()
        out["dia_csoport"] = group_mean(out["dia"].assign(task="diavaltas"), ["task"], ["ido_s", "rossz_irany", "folosleges"])
    sus = load(folder, "sus")
    if not sus.empty:
        out["sus"] = sus.pivot_table(index="participant", columns="target", values="score", aggfunc="last").reset_index()
        out["sus_csoport"] = group_mean(sus, ["target"], ["score"])
    times = load(folder, "idonaplo")
    if not times.empty:
        times = times[times["time"] == times.groupby("participant")["time"].transform("max")].copy()
        times["condition"] = times["condition"].fillna("")
        times["perc"] = times["ms"] / 60000
        out["idok"] = times[["participant", "part", "condition", "status", "perc"]]
        out["idok_csoport"] = group_mean(times[times["status"] != "megszakítva"], ["part", "condition"], ["perc"])
    if not out:
        print(f"Nincs adat: {folder}")
        return
    for name, df in out.items():
        df.round(3).to_csv(folder / f"osszesites_{name}.csv", index=False, encoding="utf-8-sig")
        print(f"\n== {name}\n{df.round(2).to_string(index=False)}")


if __name__ == "__main__":
    main(Path(sys.argv[1]) if len(sys.argv) > 1 else REPO / "docs" / "data" / "userstudy")
