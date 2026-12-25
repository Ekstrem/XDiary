// FE-058: структурная проверка экрана выбора занятий и контрактных правок 07-activities-contract.
// Запуск: node 5-tech-backlog/front-end/FE-058-activities-pick-test.js
"use strict";
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");

const root = path.resolve(__dirname, "../..");
const app = fs.readFileSync(path.join(root, "8-front/js/app.js"), "utf8");
const api = fs.readFileSync(path.join(root, "8-front/js/api.js"), "utf8");
const html = fs.readFileSync(path.join(root, "8-front/index.html"), "utf8");
const css = fs.readFileSync(path.join(root, "8-front/css/styles.css"), "utf8");
const sw = fs.readFileSync(path.join(root, "8-front/sw.js"), "utf8");

let passed = 0;
function ok(name, condition) {
  assert.ok(condition, name);
  passed += 1;
  console.log("ok", passed, "-", name);
}
function has(source, needle) { return source.includes(needle); }

// §2/§4.1: sync-тело — только metrics, windowDays не шлём.
ok("sync отправляет только metrics", has(api, 'post("/api/v1/garmin/sync", { config: { metrics: metrics } })'));
ok("windowDays из sync-вызова убран", !has(app, "windowDays: s && s.windowDays"));
ok("fetchActivities снят из api.js", !has(api, "fetch-activities"));
ok("fetchActivities не вызывается из app.js", !has(app, "Api.garmin.fetchActivities"));

// §4.3: чтение кандидатов.
ok("activities читает GET /garmin/activities", has(api, 'get("/api/v1/garmin/activities"'));

// §3: экран выбора.
ok("модалка выбора есть", has(html, 'id="garmin-pick-modal"'));
ok("список кандидатов есть", has(html, 'id="garmin-pick-list"'));
ok("кнопка «Добавить» есть", has(html, 'id="garmin-pick-add"'));
ok("стили списка есть", has(css, ".garmin-pick-list"));
ok("кандидат рендерится чекбоксом", has(app, 'cb.type = "checkbox";'));
ok("imported блокирует повторное добавление", has(app, "cb.disabled = r.imported;"));
ok("маркеры ❤/🖤 по imported", has(app, '(r.imported ? "❤ " : "🖤 ")'));

// §4.5: добавление только отмеченных через start-from-garmin.
ok("добавление через startFromGarmin", has(app, "Api.journal.startFromGarmin({ startedAt: r.startedAt, durationMin: r.durationMin, garminId: r.activityId })"));
ok("добавляются только отмеченные", has(app, '#garmin-pick-list input:checked'));
ok("после добавления — визард первой записи (GA-02)", has(app, "if (firstId) openWizard(firstId);"));

// §2.2/§3: прогресс задания и его текст.
ok("опрос state.job есть", has(app, "function pollGarminJob"));
ok("текст прогресса с mode", has(app, 'job.mode === "initial" ? "первая, за год" : "обновление"'));

// §4.6: время как есть, секунды → минуты.
ok("startTimeLocal без конвертации зоны", has(app, "it.start || it.startTimeLocal"));
ok("секунды обрезаются до минут", has(app, '.replace(/(:\\d\\d)$/, "")'));

// §5: 429 — локальный запрет повтора.
ok("429 обрабатывается", has(app, "e.status === 429"));
ok("кнопка блокируется на retryAfterSec", has(app, "garminLockSyncButtons"));

// Версии парой.
ok("APP_VERSION поднята", has(app, 'APP_VERSION = "0.127"'));
ok("CACHE соответствует версии", has(sw, 'CACHE = "xdiary-v127"'));

// Негативные контроли.
const noMetrics = api.replace('{ config: { metrics: metrics } }', '{ config: {} }');
ok("Негативный контроль: пустое sync-тело было бы замечено", !has(noMetrics, '{ config: { metrics: metrics } }'));
const noPick = html.replace('id="garmin-pick-modal"', 'id="garmin-pick-modal-X"');
ok("Негативный контроль: снятая модалка была бы замечена", !has(noPick, 'id="garmin-pick-modal"'));

console.log("FE-058 structural tests:", passed + "/" + passed, "OK");
