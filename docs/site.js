// The same numbers and rules as the program (src/FanCurve.cs, src/Choices.cs).
const TEMPS = [50, 60, 70, 80, 90], FLOORS = [25, 25, 35, 50, 70];
const PRESETS = { quiet: [25, 30, 40, 60, 85], balanced: [30, 40, 55, 75, 100], cool: [45, 55, 70, 90, 100], max: [100, 100, 100, 100, 100] };
const $ = id => document.getElementById(id);
const chart = $("chart"), temp = $("temp"), out = $("out"), rotor = $("rotor");
const radio = value => document.querySelector(`input[name=mode][value=${value}]`);
let custom = [30, 35, 45, 65, 90], points = PRESETS.balanced, percent = 0, turkish = false;

const x = t => 48 + (t - 40) / 60 * 540, y = p => 12 + (100 - p) / 100 * 270;
const pct = v => turkish ? `%${v}` : `${v}%`;

function speedAt(t) {
  if (t > 90) return 100;
  if (t <= 50) return points[0];
  const i = Math.min(3, Math.floor((t - 50) / 10));
  return Math.ceil(points[i] + (points[i + 1] - points[i]) * (t - TEMPS[i]) / 10);
}

function draw() {
  const t = +temp.value;
  percent = speedAt(t);
  const path = `M${x(40)},${y(points[0])}` + points.map((p, i) => `L${x(TEMPS[i])},${y(p)}`).join("") + `L${x(90)},${y(100)}L${x(100)},${y(100)}`;
  chart.innerHTML =
    [0, 25, 50, 75, 100].map(p => `<line class="grid" x1="48" x2="588" y1="${y(p)}" y2="${y(p)}"/><text x="38" y="${y(p) + 5}" text-anchor="end">${pct(p)}</text>`).join("") +
    [40, 50, 60, 70, 80, 90, 100].map(v => `<text x="${x(v)}" y="312" text-anchor="middle">${v}°</text>`).join("") +
    `<path class="area" d="${path}L${x(100)},${y(0)}L${x(40)},${y(0)}Z"/><path class="curve" d="${path}"/>` +
    `<line class="line" x1="${x(t)}" x2="${x(t)}" y1="${y(100)}" y2="${y(0)}"/>` +
    points.map((p, i) => `<circle class="grab" data-i="${i}" cx="${x(TEMPS[i])}" cy="${y(p)}" r="24"/><circle class="dot" data-i="${i}" cx="${x(TEMPS[i])}" cy="${y(p)}" r="8"/>`).join("") +
    `<circle class="here" cx="${x(t)}" cy="${y(percent)}" r="9"/>`;
  out.innerHTML = `<b class="${t >= 90 ? "hot" : ""}">${t}°</b>${turkish ? "fan " + pct(percent) : "fan at " + pct(percent)}`;
}

function edit(index, value) {
  value = Math.min(100, Math.max(FLOORS[index], Math.round(value / 5) * 5));
  let last = 0;
  custom = points.map((p, i) => last = Math.max(last, FLOORS[i], i < index ? Math.min(p, value) : i === index ? value : p));
  points = custom;
  radio("custom").checked = true;
  draw();
}

let held = null;
chart.addEventListener("pointerdown", e => {
  if (!e.target.dataset.i) return;
  held = +e.target.dataset.i;
  chart.setPointerCapture(e.pointerId);
});
chart.addEventListener("pointermove", e => {
  if (held === null) return;
  const box = chart.getBoundingClientRect();
  edit(held, 100 - ((e.clientY - box.top) / box.height * 320 - 12) / 270 * 100);
});
for (const end of ["pointerup", "pointercancel"]) chart.addEventListener(end, () => held = null);
for (const input of document.querySelectorAll("input[name=mode]"))
  input.addEventListener("change", () => { points = PRESETS[input.value] ?? custom; draw(); });
temp.addEventListener("input", draw);

if (!matchMedia("(prefers-reduced-motion: reduce)").matches) {
  let angle = 0, speed = 0, before = 0;
  const turn = now => {
    const dt = Math.min(50, now - before);
    before = now;
    speed += (percent - speed) * dt / 400; // a real fan needs a moment
    angle = (angle + speed * dt * 0.0075) % 360;
    rotor.style.transform = `rotate(${angle}deg)`;
    requestAnimationFrame(turn);
  };
  requestAnimationFrame(turn);
}

const texts = [...document.querySelectorAll("[data-tr]")].map(e => [e, e.textContent, e.dataset.tr]);
const labels = [...document.querySelectorAll("[data-tr-label]")].map(e => [e, e.getAttribute("aria-label"), e.dataset.trLabel]);
const titles = [document.title, "CoolCurve: Windows laptoplar için fan kontrolü"];
const alts = [$("window").alt, "CoolCurve penceresi: solda sıcaklıklar ve fan hızları, sağda modlar ve eğri"];
function language(tr) {
  turkish = tr;
  document.documentElement.lang = tr ? "tr" : "en";
  document.title = titles[+tr];
  for (const [e, en, trText] of texts) e.textContent = tr ? trText : en;
  for (const [e, en, trText] of labels) e.setAttribute("aria-label", tr ? trText : en);
  $("window").src = tr ? "img/window.tr.png" : "img/window.png";
  $("window").alt = alts[+tr];
  $("lang").textContent = tr ? "English" : "Türkçe";
  $("lang").lang = tr ? "en" : "tr";
  draw();
}
const stored = () => { try { return localStorage.getItem("lang"); } catch { return null; } };
$("lang").addEventListener("click", () => {
  language(!turkish);
  try { localStorage.setItem("lang", turkish ? "tr" : "en"); } catch { }
});
language((stored() ?? navigator.language.slice(0, 2)) === "tr");
