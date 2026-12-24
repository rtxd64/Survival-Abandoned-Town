import html
import json
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

folder = Path(__file__).parent
data = json.loads((folder / "results.json").read_text(encoding="utf-8-sig"))
rows = []
cards = []
for index, result in enumerate(data["results"], 1):
    passed = result["passed"]
    badge = "PASS" if passed else "FAIL"
    rows.append(f"<tr><td>{index:02}</td><td><b>{html.escape(result['method'])}</b> <code>{html.escape(result['path'])}</code></td><td>{html.escape(result['name'])}</td><td><span class='badge {'ok' if passed else 'bad'}'>{badge}</span></td><td>{result['status']}</td></tr>")
    body = html.escape(json.dumps(result["response"], ensure_ascii=False, indent=2))
    cards.append(f"<section><header><span class='badge {'ok' if passed else 'bad'}'>{badge}</span> <b>{html.escape(result['method'])} {html.escape(result['path'])}</b><small>HTTP {result['status']} · {html.escape(result['name'])}</small></header><pre>{body}</pre></section>")

page = f"""<!doctype html><html lang="th"><meta charset="utf-8"><title>Survival Game API — Test Results</title>
<style>
*{{box-sizing:border-box}} body{{margin:0;background:#eef2f7;color:#17212b;font:16px 'Segoe UI',Tahoma,Arial,sans-serif;padding:38px}}
main{{max-width:1180px;margin:auto}} h1{{font-size:32px;margin:0 0 5px}} .sub{{color:#627184;margin-bottom:24px}}
.summary{{background:#fff;border:1px solid #d9e1eb;border-radius:14px;padding:23px 27px;box-shadow:0 8px 24px #17212b10}}
.big{{font-size:26px;font-weight:700;color:#147d52}} table{{border-collapse:collapse;width:100%;margin-top:18px}} th,td{{padding:12px 14px;text-align:left;border-bottom:1px solid #e4e9ef}} th{{color:#566477;background:#f7f9fb}} code{{background:#eff3f7;padding:3px 6px;border-radius:5px}}
.badge{{display:inline-block;border-radius:20px;padding:4px 10px;font-size:12px;font-weight:800;letter-spacing:.3px}} .ok{{background:#d9f6e7;color:#087443}} .bad{{background:#ffe1e1;color:#b42318}}
.details{{margin-top:24px;display:grid;grid-template-columns:1fr 1fr;gap:14px}} section{{background:white;border:1px solid #d9e1eb;border-radius:12px;padding:16px;break-inside:avoid}} header{{display:flex;align-items:center;gap:8px;flex-wrap:wrap}} small{{width:100%;color:#6c7888;margin-left:52px}} pre{{background:#101923;color:#d5e5f5;border-radius:8px;padding:13px;overflow:hidden;font:12px Consolas,monospace;white-space:pre-wrap;margin:12px 0 0}}
.foot{{color:#6c7888;font-size:13px;margin-top:20px}} @media print{{body{{background:white;padding:20px}} .summary,section{{box-shadow:none}}}}
</style><main><div class="summary"><h1>Survival Game API</h1><div class="sub">รายงานผลทดสอบ endpoint · {html.escape(data['tested_at'])}</div><div class="big">{data['passed']} / {data['total']} ผ่าน</div><div class="sub">เซิร์ฟเวอร์ {html.escape(data['base_url'])} · ล้มเหลว {data['failed']} รายการ</div><table><thead><tr><th>#</th><th>คำขอ</th><th>หน้าที่</th><th>ผล</th><th>HTTP</th></tr></thead><tbody>{''.join(rows)}</tbody></table></div><div class="details">{''.join(cards)}</div><div class="foot">ผลทดสอบคำขอจริงผ่าน API ภายในเครื่อง</div></main></html>"""
(folder / "results.html").write_text(page, encoding="utf-8")

# Save a portable PNG proof of the completed run for the assignment submission.
font_path = Path(r"C:\Windows\Fonts\tahoma.ttf")
font_bold_path = Path(r"C:\Windows\Fonts\tahomabd.ttf")
font = ImageFont.truetype(str(font_path), 22)
small = ImageFont.truetype(str(font_path), 17)
bold = ImageFont.truetype(str(font_bold_path), 24)
title = ImageFont.truetype(str(font_bold_path), 36)
image = Image.new("RGB", (1440, 760), "#eef2f7")
draw = ImageDraw.Draw(image)
draw.rounded_rectangle((44, 38, 1396, 722), radius=22, fill="white", outline="#d9e1eb", width=2)
draw.text((78, 68), "Survival Game API", font=title, fill="#17212b")
draw.text((80, 121), f"Test run: {data['tested_at']}  |  {data['base_url']}", font=small, fill="#627184")
draw.text((80, 168), f"{data['passed']} / {data['total']} passed", font=bold, fill="#147d52")
draw.text((80, 207), "All API endpoint checks", font=font, fill="#17212b")
headers = [("#", 82), ("REQUEST", 142), ("PURPOSE", 580), ("RESULT", 1100), ("HTTP", 1250)]
draw.rounded_rectangle((76, 252, 1364, 303), radius=8, fill="#f3f6f9")
for label, x in headers:
    draw.text((x, 266), label, font=small, fill="#566477")
for i, result in enumerate(data["results"]):
    y = 314 + i * 58
    if i % 2 == 0:
        draw.rounded_rectangle((76, y, 1364, y + 53), radius=6, fill="#fbfcfd")
    draw.text((88, y + 14), f"{i+1:02}", font=small, fill="#17212b")
    draw.text((142, y + 14), f"{result['method']}  {result['path']}", font=font, fill="#17212b")
    draw.text((580, y + 15), result["name"], font=small, fill="#455468")
    passed = result["passed"]
    color = "#087443" if passed else "#b42318"
    draw.rounded_rectangle((1100, y + 8, 1190, y + 44), radius=18, fill="#d9f6e7" if passed else "#ffe1e1")
    draw.text((1118, y + 15), "PASS" if passed else "FAIL", font=small, fill=color)
    draw.text((1250, y + 14), str(result["status"]), font=font, fill="#17212b")
draw.line((78, 675, 1360, 675), fill="#e4e9ef", width=1)
draw.text((80, 688), "Actual HTTP requests sent to the local API. Full response bodies are in results.json / results.md.", font=small, fill="#627184")
(folder / "screenshots").mkdir(exist_ok=True)
image.save(folder / "screenshots" / "API-test-results.png")
