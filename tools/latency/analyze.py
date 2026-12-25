import sys
import pandas as pd
import matplotlib.pyplot as plt

df = pd.concat(pd.read_csv(f) for f in sys.argv[1:])
# Az első tíz mintát minden címkénél külön bemelegítésként dobjuk el. Ismételt futásnál ezért minden mérésnek egyedi
# címkét kell adni.
df = df[df.groupby("label").cumcount() >= 10]
stats = df.groupby("label")["rtt_ms"].agg(
    n="count", median="median", mean="mean", std="std",
    p95=lambda s: s.quantile(0.95), min="min", max="max")
print(stats.round(2))
stats.round(2).to_csv("osszesites.csv")
df.boxplot(column="rtt_ms", by="label")
plt.ylabel("RTT (ms)"); plt.suptitle(""); plt.title("Körbejárási idő")
plt.savefig("rtt_boxplot.png", dpi=200)
