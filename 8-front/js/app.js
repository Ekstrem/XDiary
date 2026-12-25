/* XDiary — логика приложения (визард-запись, журнал, партнёры, каталог, настройки) */
(function () {
  "use strict";

  function $(id) { return document.getElementById(id); }

  var CSV_HEADERS = ["id", "started_at", "duration_min", "partner", "place", "positions", "tags", "costumes", "toys", "fantasies", "contraceptives", "contraceptive_count", "orgasms_me", "orgasms_partner", "orgasm_me_type", "orgasm_me_rating", "orgasm_partner_type", "orgasm_partner_rating", "garmin"];
  var STEPS = ["Дата", "Партнёр", "Место", "Позы", "Аксессуары", "Контрацепция", "Длительность", "Оргазмы", "Итог"];
  var POSITIONS = [
    "Миссионерская", "Догги (сзади)", "Наездница (сверху)", "Обратная наездница",
    "Ложки", "69", "Стоя", "Сидя (на коленях)", "Оральный", "Коленно-локтевая",
    "Ножницы", "Миссионерская (ноги вверх)"
  ];
  var DURATION_PRESETS = [10, 15, 20, 30, 45, 60, 90];

  var KIND_ORDER = ["costume", "toy", "fantasy", "contraception"];
  var KIND_META = {
    costume: { title: "Костюмчики", single: "Костюм", icon: "🧥" },
    toy: { title: "Игрушки", single: "Игрушка", icon: "🧸" },
    fantasy: { title: "Фантазии", single: "Фантазия", icon: "✨" },
    contraception: { title: "Контрацепция", single: "Средство", icon: "🍥" }
  };
  var KIND_FIELD = { costume: "costumes", toy: "toys", fantasy: "fantasies", contraception: "contraceptives" };

  // состояние
  var draft = null;
  var wizardStep = 0;
  var editingId = null;
  var editingPartnerId = null;
  var partnerEditReturn = "partners";
  var partnerEditPhotoData = "";
  var partnerEditGender = "female";
  var myGender = "male";
  var catalogKind = "costume";
  var editingCatalogId = null;
  var catalogEditKind = "costume";
  var catalogEditBrand = "";
  var catalogEditArchived = false;
  var catalogEditPartner = "";
  var catalogEditReturn = "catalog";
  var catalogEditPhotoData = "";

  var detailRecordId = null;
  var detailMetric = "hr";
  var detailWindow = 30;
  var METRIC_ORDER = ["hr", "stress", "body_battery"];
  var METRIC_META = {
    hr: { label: "Пульс", color: "#e0567a", unit: "уд/мин" },
    stress: { label: "Стресс", color: "#f0a04b", unit: "" },
    body_battery: { label: "Body Battery", color: "#4ade80", unit: "" },
    hrv: { label: "HRV", color: "#60a5fa", unit: "мс" }
  };

  var trendMetric = "stress";
  var trendTab = "trends";
  var TREND_META = {
    stress: { label: "Стресс", color: "#f0a04b", field: "stress" },
    resting_hr: { label: "Пульс покоя", color: "#e0567a", field: "resting_hr" },
    sleep: { label: "Сон (оценка)", color: "#4ade80", field: "score" },
    hrv: { label: "HRV", color: "#60a5fa", field: "hrv" }
  };
  var RU_MONTHS = { "янв": 1, "фев": 2, "мар": 3, "апр": 4, "май": 5, "июн": 6, "июл": 7, "авг": 8, "сен": 9, "окт": 10, "ноя": 11, "дек": 12 };
  var pendingImport = null;

  var APP_VERSION = "0.127"; // синхронизировать с CACHE в sw.js

  // ---- утилиты ----
  function pad(n) { return String(n).padStart(2, "0"); }
  function uuid() {
    if (window.crypto && crypto.randomUUID) return crypto.randomUUID();
    return "id-" + Date.now() + "-" + Math.random().toString(36).slice(2);
  }
  function toInputValue(d) {
    return d.getFullYear() + "-" + pad(d.getMonth() + 1) + "-" + pad(d.getDate()) +
      "T" + pad(d.getHours()) + ":" + pad(d.getMinutes());
  }
  function fmtDateTime(iso) {
    if (!iso) return "";
    var d = new Date(iso);
    if (isNaN(d.getTime())) return iso;
    return pad(d.getDate()) + "." + pad(d.getMonth() + 1) + "." + d.getFullYear() +
      " " + pad(d.getHours()) + ":" + pad(d.getMinutes());
  }
  function minuteKeyFromDate(d) {
    return d.getFullYear() + "-" + pad(d.getMonth() + 1) + "-" + pad(d.getDate()) +
      "T" + pad(d.getHours()) + ":" + pad(d.getMinutes());
  }
  function toMinuteKey(iso) {
    var d = new Date(iso);
    if (isNaN(d.getTime())) return null;
    return minuteKeyFromDate(d);
  }
  function toDateKey(iso) {
    var s = String(iso || "");
    if (/^\d{4}-\d{2}-\d{2}$/.test(s)) return s;
    var d = new Date(s);
    if (isNaN(d.getTime())) return null;
    return d.getFullYear() + "-" + pad(d.getMonth() + 1) + "-" + pad(d.getDate());
  }
  function esc(s) {
    return String(s == null ? "" : s).replace(/[&<>"']/g, function (c) {
      return { "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c];
    });
  }
  function toast(msg, ms) {
    var t = $("toast");
    // FE-046 (#27): в документе без #toast (не наша разметка / недогруженная страница)
    // эта функция бросала TypeError и «тост пуст» выглядел как отсутствие текста.
    if (!t) { console.log("toast (нет #toast):", msg); return; }
    t.textContent = msg;
    t.classList.remove("hidden");
    clearTimeout(t._timer);
    t._timer = setTimeout(function () { t.classList.add("hidden"); }, ms || 2200);
  }

  function confirmDialog(message) {
    return new Promise(function (resolve) {
      var modal = $("confirm-modal");
      $("confirm-text").textContent = message;
      modal.classList.remove("hidden");
      function close(v) {
        modal.classList.add("hidden");
        $("confirm-yes").removeEventListener("click", yes);
        $("confirm-no").removeEventListener("click", no);
        resolve(v);
      }
      function yes() { close(true); }
      function no() { close(false); }
      $("confirm-yes").addEventListener("click", yes);
      $("confirm-no").addEventListener("click", no);
    });
  }

  var VIEWS = ["splash", "lock", "onboarding", "journal", "partners", "catalog", "trends", "settings", "wizard", "partner-edit", "catalog-edit", "detail"];
  var TAB_VIEWS = ["journal", "partners", "catalog", "trends", "settings"];
  var bootSettled = false; // FE-046: сторож сплэша работает только до первого настоящего экрана
  function showView(name) {
    if (name !== "splash") bootSettled = true;
    VIEWS.forEach(function (v) {
      var el = $("view-" + v);
      if (el) el.classList.toggle("hidden", v !== name);
    });
    var hasTab = TAB_VIEWS.indexOf(name) !== -1;
    if ($("tabbar")) $("tabbar").classList.toggle("hidden", !hasTab);
    TAB_VIEWS.forEach(function (t) {
      if ($("tab-" + t)) $("tab-" + t).classList.toggle("active", t === name && hasTab);
    });
  }
  // FE-027: любой промис маршрута (IndexedDB/сеть) не должен держать экран вечно
  function withTimeout(p, ms, fallback) {
    return Promise.race([p, new Promise(function (resolve) { setTimeout(function () { resolve(fallback); }, ms); })]);
  }
  // FE-022: гарантируем, что при любом состоянии виден ровно один экран
  // FE-029: и что замок не висит, если PIN фактически нет
  // FE-032: легаси-PIN (создан старой сборкой, ни разу не подтверждён) — снимаем и не запираем.
  // cb(true) — запись была легаси и снята; cb(false) — PIN реальный (запираем как обычно).
  function resolvePinGate(cb) {
    var verified = false;
    try { verified = !!localStorage.getItem("xdiary.pin.verified") || !!localStorage.getItem("xdiary.pin.lastSuccess"); } catch (e) {}
    Pin.pinInfo().then(function (info) {
      if (info && info.legacy && !verified) {
        console.log("pin-gate: легаси-PIN без schema и не подтверждён — снимаем, экран PIN не показываем");
        withTimeout(Pin.removePin(), 2000, null).then(function () {
          toast("Старый PIN сброшен — вы не устанавливали его");
          cb(true);
        }, function () { cb(true); });
        return;
      }
      cb(false);
    }, function (e) { console.error("pin-gate/pinInfo:", e); cb(false); });
  }
  function ensureView() {
    var any = false;
    for (var i = 0; i < VIEWS.length; i++) {
      // P0 (отчёт @TE 2026-11-06 04:32): `splash` — не экран, а заставка. Если считать её «видимым экраном»,
      // страховка ниже никогда не срабатывает и приложение остаётся на заставке навсегда.
      if (VIEWS[i] === "splash") continue;
      var el = $("view-" + VIEWS[i]);
      if (el && !el.classList.contains("hidden")) { any = true; break; }
    }
    if (!any) {
      try { showView("lock"); lock(); } catch (e) {
        console.error("ensureView/lock:", e);
        forceVisibleScreen("ensureView: lock() бросил");
      }
      return;
    }
    var lockEl = $("view-lock");
    if (lockEl && !lockEl.classList.contains("hidden")) {
      // FE-032: неизвестный hasPin (сбой IndexedDB) считаем «PIN нет», иначе вечный экран без выхода
      var goNoPin = function (why) {
        console.log("ensureView: hasPin=unknown (" + why + ") -> fallback: считаем, что PIN нет");
        if (!Api.config.token()) { openOnboarding(); return; }
        afterAuth();
      };
      withTimeout(Pin.hasPin(), 1500, false).then(function (hasPin) {
        if (!hasPin) {
          console.log("ensureView: view-lock показан, но Pin.hasPin=false -> онбординг");
          if (!Api.config.token()) { openOnboarding(); return; }
          afterAuth();
          return;
        }
        // FE-032: hasPin=true мог быть легаси-записью — снимаем, если PIN не подтверждали
        resolvePinGate(function (cleared) {
          if (!cleared) return; // настоящий PIN — экран ввода остаётся
          if (!Api.config.token()) { openOnboarding(); return; }
          afterAuth();
        });
      }, function (e) { console.error("ensureView/hasPin:", e); goNoPin("err"); });
    }
  }

  function avatarHtml(o) {
    if (o.photo) return '<img class="avatar" src="' + o.photo + '" alt="">';
    var initial = (o.name || "?").trim().charAt(0).toUpperCase() || "?";
    return '<span class="avatar avatar-initial">' + esc(initial) + "</span>";
  }

  function fileToResizedDataUrl(file, maxSize) {
    return new Promise(function (resolve, reject) {
      var reader = new FileReader();
      reader.onload = function () {
        var img = new Image();
        img.onload = function () {
          var scale = Math.min(1, maxSize / Math.max(img.width, img.height));
          var w = Math.max(1, Math.round(img.width * scale));
          var h = Math.max(1, Math.round(img.height * scale));
          var canvas = document.createElement("canvas");
          canvas.width = w; canvas.height = h;
          canvas.getContext("2d").drawImage(img, 0, 0, w, h);
          resolve(canvas.toDataURL("image/jpeg", 0.85));
        };
        img.onerror = reject;
        img.src = reader.result;
      };
      reader.onerror = reject;
      reader.readAsDataURL(file);
    });
  }

  function fillDatalist(id, set) {
    var dl = $(id);
    dl.innerHTML = "";
    Array.from(set).sort(function (a, b) { return a.localeCompare(b, "ru"); }).forEach(function (v) {
      var o = document.createElement("option");
      o.value = v;
      dl.appendChild(o);
    });
  }

  // ---- блокировка ----
  function ensureToken(pin) {
    // FE-042 / ADR-021: PIN — локальный замок устройства. Серверный PIN не заводим
    // и не передаём: обёртки /privacy/pin/* удалены из api.js в 0.109 (этап 3, FE-049); сами эндпоинты — этап 3 на стороне BE.
    return Api.auth.login(pin);
  }
  function showLockScreen() {
    // FE-029/FE-032: причина показа замка — в консоль, чтобы не гадать по E2E
    var pinVerified = false;
    try { pinVerified = !!localStorage.getItem("xdiary.pin.verified") || !!localStorage.getItem("xdiary.pin.lastSuccess"); } catch (e) {}
    console.log("showLockScreen: hasPin=true, pinVerified=" + pinVerified + ", lockVisible=true, hasToken=" + !!Api.config.token() + ", clientId=" + !!localStorage.getItem("xdiary.clientId"));
    $("pin-input").value = "";
    $("pin-error").classList.add("hidden");
    showView("lock");
    setTimeout(function () { $("pin-input").focus(); }, 60);
  }
  // FE-026: журнал только с токеном — иначе API даёт 401-шторм
  function openJournal() {
    if (!Api.config.token()) { openOnboarding(); return; }
    showView("journal");
    renderJournal();
  }

  // FE-018 ч.2: клиент-идентификация — телефон → SMS OTP → client-JWT → link-partner
  var onbClientId = "";
  // FE-033: предупреждение о неудачном link-client после создания партнёра
  var partnerLinkWarning = "";
  // FE-031: clientId есть и в localStorage — onbClientId мог сброситься (openOnboarding)
  function storedClientId() { try { return localStorage.getItem("xdiary.clientId") || ""; } catch (e) { return ""; } }
  function afterAuth() {
    // FE-026 (вариант A): без client-JWT API не вызываем — только онбординг; legacy-флаг не удаляем
    if (!Api.config.token() || !localStorage.getItem("xdiary.clientId")) { openOnboarding(); return; }
    // FE-027: me() с таймаутом — иначе экран блокировки остаётся навсегда
    withTimeout(Api.clients.me(), 2500, null).then(function (c) {
      if (c && c.verified && c.displayName) { openJournal(); return; }
      // FE-029/FE-031: подтверждён, но «я» не привязано — всегда шаг привязки, не телефон заново
      if (c && c.verified) { onbClientId = (c.id || "") || storedClientId(); showProfileStep(); return; }
      if (c === null) {
        // FE-052: таймаут me() — это НЕ «нет клиента». Раньше онбординг открывался молча,
        // и пользователь (и E2E) видел пустой тост: «Вход не завершился… Тост=""».
        forceVisibleScreen("afterAuth/me: таймаут");
        return;
      }
      openOnboarding();
    }).catch(function (e) {
      console.error("afterAuth/me:", e);
      // FE-052: 5xx/сеть/таймаут — видимая ошибка с «Повторить», а не молчаливый онбординг.
      // 404 — сессия есть, клиента нет: онбординг уместен, но с сообщением (не пустой тост).
      var st = e && e.status;
      if (st === undefined || st === 0 || st >= 500) {
        forceVisibleScreen("afterAuth/me: " + (st ? "HTTP " + st : "нет связи"));
        return;
      }
      if (st === 404) {
        try { toast("Профиль не найден на сервере — заполните заново", 6000); } catch (e2) {}
      }
      openOnboarding();
    });
  }
  function openOnboarding() {
    onbClientId = "";
    showView("onboarding");
    // startup-api-error (#25): при отсутствии элемента функция падала и экран не появлялся —
    // поэтому каждый доступ защищён, а не «мы уверены, что разметка на месте».
    if ($("onb-phone")) $("onb-phone").classList.remove("hidden");
    if ($("onb-otp")) $("onb-otp").classList.add("hidden");
    if ($("onb-link")) $("onb-link").classList.add("hidden");
    if ($("onb-profile")) $("onb-profile").classList.add("hidden");
    if ($("onb-phone-input")) $("onb-phone-input").value = "";
    if ($("onb-otp-input")) $("onb-otp-input").value = "";
    if ($("onb-otp-phone")) $("onb-otp-phone").textContent = "";
  }
  // Крайняя страховка: экран ОБЯЗАН быть, и ошибка ОБЯЗАНА быть видимой (критерий 3 FE-046).
  function forceVisibleScreen(why) {
    console.log("forceVisibleScreen:", why);
    try { showView("onboarding"); } catch (e) { console.error("forceVisibleScreen/showView:", e); }
    try {
      // FE-052: в UI нет кнопки «Повторить» (текст её обещал) — обещаем только то, что есть: обновление.
      toast("Нет связи с сервером: не удалось загрузить данные. Проверьте сеть и обновите страницу.", 8000);
    } catch (e2) { console.error("forceVisibleScreen/toast:", e2); }
  }
  // FE-038 (0.88): шаг «Кто вы?» — имя и пол в профиль клиента, партнёра не создаём
  var onbGender = "";
  function onbProfileReady() {
    var name = ($("onb-name").value || "").trim();
    if ($("btn-onb-profile")) $("btn-onb-profile").disabled = !(name && onbGender);
    return name;
  }
  function selectOnbGender(g) {
    onbGender = g;
    ["male", "female"].forEach(function (x) {
      var el = $("onb-gender-" + x);
      if (el) el.classList.toggle("active", x === g);
    });
    onbProfileReady();
  }
  function showOnbProfileError(msg) {
    var el = $("onb-profile-error");
    if (!el) return;
    if (msg) { el.textContent = msg; el.classList.remove("hidden"); }
    else { el.textContent = ""; el.classList.add("hidden"); }
  }
  function showProfileStep() {
    showView("onboarding");
    $("onb-phone").classList.add("hidden");
    $("onb-otp").classList.add("hidden");
    if ($("onb-link")) $("onb-link").classList.add("hidden");
    $("onb-profile").classList.remove("hidden");
    onbGender = "";
    if ($("onb-name")) $("onb-name").value = "";
    showOnbProfileError("");
    onbProfileReady();
    if ($("onb-name")) $("onb-name").focus();
  }
  function submitOnbProfile() {
    var name = onbProfileReady();
    showOnbProfileError("");
    if (!name || !onbGender) { onbProfileReady(); return; }
    $("btn-onb-profile").disabled = true;
    Api.clients.profileSave({ DisplayName: name, Gender: onbGender }).then(function () {
      toast("Сохранено");
      openJournal();
    }, function (e) {
      console.error("profileSave error:", e);
      $("btn-onb-profile").disabled = false;
      showOnbProfileError("Не удалось сохранить: " + apiErrorText(e, "ошибка"));
    });
  }
  // P0 (2026-11-08): ошибки register/verify должны быть видны, а не глотаться
  function showOnbError(elId, text) {
    var el = $(elId);
    if (!el) return;
    if (text) { el.textContent = text; el.classList.remove("hidden"); }
    else { el.textContent = ""; el.classList.add("hidden"); }
  }
  function apiErrorText(e, fallback) {
    var parts = [];
    var msg = "";
    if (e && e.data) msg = typeof e.data === "string" ? e.data : (e.data.message || e.data.title || e.data.detail || JSON.stringify(e.data));
    else if (e && e.message) msg = e.message;
    // P0: сетевой сбой — текст уже содержит фактический адрес
    if (e && e.status === 0) return (fallback ? fallback + ": " : "") + (msg || "нет связи с сервером");
    if (e && e.status) parts.push("HTTP " + e.status);
    if (e && e.status >= 500) parts.push("сервер ответил " + e.status + ", повторите");
    if (e && e.base && String(msg).indexOf(e.base) === -1) parts.push("адрес: " + e.base);
    if (msg) parts.push(String(msg).slice(0, 200));
    // FE-035: версия сборки в тексте — скриншот владельца сразу говорит, какая сборка
    return (fallback ? fallback + ": " : "") + (parts.length ? parts.join(" · ") : "неизвестная ошибка") + " [v" + APP_VERSION + "]";
  }
  // deliveryHint: превращает {channel, ok} в честный текст. Контракт на 2026-11-06
  // дважды менялся (409 vs идемпотентный 200), поэтому читаем delivery В ОБОИХ ответах —
  // тогда UI не зависит от того, какой вариант победит.
  function deliveryHint(dl) {
    if (!dl || typeof dl !== "object") return "";
    var ch = dl.channel;
    if (ch === "none") return " Канал доставки не настроен — код может не прийти.";
    if (!ch) return "";
    if (dl.ok === false) return " Канал «" + ch + "» сейчас недоступен — код может не прийти.";
    return " Код отправлен в «" + ch + "».";
  }
  // Запрос @TL 2026-11-06 21:18: сервер отвечает 200 даже когда код не дошёл
  // (Telegram с прода недостижим), поэтому «код отправлен» — утверждение, которого мы не знаем.
  var otpHintTimer = null;
  function showOtpStep(phone, delivery) {
    $("onb-phone").classList.add("hidden");
    $("onb-otp").classList.remove("hidden");
    $("onb-otp-phone").textContent = phone;
    $("onb-otp-input").value = "";
    // нейтральная формулировка: просим код, но доставку не подтверждаем
    showOnbError("onb-otp-error", "Мы запросили код для этого номера." + deliveryHint(delivery) + " Введите его ниже; если в течение минуты он не пришёл — проверьте Telegram и нажмите «Запросить код заново».");
    if (otpHintTimer) { clearTimeout(otpHintTimer); }
    otpHintTimer = setTimeout(function () {
      otpHintTimer = null;
      if (!$("onb-otp") || $("onb-otp").classList.contains("hidden")) return;
      showOnbError("onb-otp-error", "Код не пришёл? Проверьте, что Telegram доступен, и нажмите «Запросить код заново». Если и это не помогло — вход сейчас недоступен, сообщите об этом.");
    }, 45000);
    $("onb-otp-input").focus();
  }
  function submitOnbPhone() {
    var phone = $("onb-phone-input").value.trim();
    showOnbError("onb-phone-error", "");
    if (!phone) { showOnbError("onb-phone-error", "Введите номер телефона"); return; }
    Api.clients.register(phone).then(function (res) {
      console.error("register response keys: " + JSON.stringify(res && Object.keys(res)));
      onbClientId = (res && (res.id || res.aggregateId || res.clientId)) || "";
      if (!onbClientId) { showOnbError("onb-phone-error", "Сервер не вернул id клиента — попробуйте ещё раз."); return; }
      try { localStorage.setItem("xdiary.clientId", onbClientId); } catch (e) {}
      showOtpStep(phone, res && res.delivery);
    }, function (e) {
      var text = apiErrorText(e, "Не удалось получить код");
      console.error("register error:", e);
      // Контракт @AR 2026-11-06 (api-index.yaml, канон §17): 409 — существующий номер,
      // тело СТРУКТУРИРОВАННОЕ {error, clientId, delivery}, код переотправлен;
      // 429 — лимит переотправки (1/60с на клиента, 5/час на номер), это НЕ «код неверный».
      if (e && e.status === 429) {
        showOnbError("onb-phone-error", "Слишком часто: код запрашивали недавно. Подождите минуту и попробуйте снова.");
        return;
      }
      if (e && (e.status === 400 || e.status === 409)) {
        // BE-047 предполагал clientId в теле ошибки, но `ClientsController.Register` на отказе
        // отдаёт `BadRequest(string)`, поэтому id берём только локальный (storedClientId).
        var d = (e && e.data) || {};
        var cid = d.clientId || d.aggregateId || d.id || onbClientId || storedClientId();
        if (cid) {
          onbClientId = cid;
          try { localStorage.setItem("xdiary.clientId", cid); } catch (err) {}
          showOtpStep(phone);
          // 409 по контракту несёт `delivery` — если поле есть и канал известен, говорим честно,
          // какой канал; если поля нет (старая сборка сервера) — нейтральная формулировка.
          showOnbError("onb-otp-error", "Номер уже зарегистрирован." + deliveryHint(e && e.data && e.data.delivery) + " Введите код; если не пришёл — нажмите «Запросить код заново».");
          return;
        }
      }
      showOnbError("onb-phone-error", text);
      toast("Ошибка: " + text);
    });
  }
  function submitOnbOtp() {
    var code = $("onb-otp-input").value.trim();
    showOnbError("onb-otp-error", "");
    if (!code) { showOnbError("onb-otp-error", "Введите код из Telegram"); return; }
    Api.clients.verify(onbClientId, code).then(function (res) {
      // FE-028: BE-041 — /verify отдаёт пару accessToken + refreshToken (+ token для совместимости)
      var token = (res && (res.accessToken || res.token)) || "";
      var refresh = (res && res.refreshToken) || "";
      if (!token) { showOnbError("onb-otp-error", "Сервер не вернул токен — запросите код заново."); return; }
      Api.config.setToken(token);
      Api.config.setRefresh(refresh);
      try { localStorage.setItem("xdiary.clientId", onbClientId); } catch (e) {}
      showProfileStep();
    }, function (e) {
      console.error("verify error:", e);
      showOnbError("onb-otp-error", "Код неверный или истёк — запросите новый (кнопка ниже). " + apiErrorText(e, ""));
      toast("Ошибка: " + apiErrorText(e, "код неверный"));
    });
  }
  // FE-023: статус идентификации + вход/сброс устройства из Настроек
  function renderIdentStatus() {
    var st = $("ident-status");
    if (!st) return;
    if (!Api.config.token()) { st.textContent = "не пройдена (нет входа)"; return; }
    Api.clients.me().then(function (c) {
      st.textContent = (c && c.verified)
        ? ("телефон " + (c.phone || "—") + ", подтверждён")
        : "не пройдена";
    }, function () { st.textContent = "не пройдена"; });
  }
  function renderSelfStatus() {
    if (!Api.config.token()) { if ($("self-status")) $("self-status").textContent = "не заполнен"; return; }
    Api.clients.me().then(function (c) {
      if (!$("self-status")) return;
      // 0.88 (FE-038/E7): «я» — профиль Client (displayName/gender), привязки к партнёру больше нет
      $("self-status").textContent = (c && c.displayName) ? (c.displayName + (c.gender ? " (" + c.gender + ")" : "")) : "не заполнен";
    }).catch(function () { if ($("self-status")) $("self-status").textContent = "—"; });
  }
  function lock() {
    // FE-025/026: без client-JWT — только онбординг (PIN — локальный замок поверх сессии)
    var hasClient = !!localStorage.getItem("xdiary.clientId") && !!Api.config.token();
    if (!hasClient) { openOnboarding(); return; }
    // FE-027: hasPin не должен вешать экран блокировки; FE-032: ошибка = «PIN нет»
    withTimeout(Pin.hasPin(), 1500, false).then(function (hasPin) {
      if (!hasPin) { afterAuth(); return; }
      // FE-032: легаси-запись PIN (без schema) от старой сборки — человек его не ставил.
      var pinUsed = false;
      try { pinUsed = !!localStorage.getItem("xdiary.pin.lastSuccess"); } catch (e) {}
      // P0 (отчёт @TE): pinInfo без таймаута вешал заставку при молчащем IndexedDB
      withTimeout(Pin.pinInfo(), 2000, null).then(function (info) {
        if (info && info.legacy && !pinUsed) {
          console.log("lock: легаси-PIN без schema и ни разу не введён — очищаем, идём дальше");
          withTimeout(Pin.removePin(), 2000, null).then(function () { afterAuth(); }, function () { afterAuth(); });
          return;
        }
        showLockScreen();
      }, function () { showLockScreen(); });
    }, function (e) { console.error("lock/hasPin:", e); openOnboarding(); });
  }
  function showPinError() {
    $("pin-error").classList.remove("hidden");
    $("pin-input").value = "";
    $("pin-input").focus();
  }
  function markLegacy() { try { localStorage.setItem("xdiary.legacy", "1"); } catch (e) {} }
  function unlock() {
    var pin = $("pin-input").value;
    // FE-025/AR-008: PIN — только локальный замок поверх client-JWT; FE-027: verifyPin с таймаутом
    withTimeout(Pin.verifyPin(pin), 5000, false).then(function (ok) {
      if (!ok) { showPinError(); return; }
      // FE-032: отметка «PIN реально вводился» — легаси-запись после этого не чистим
      try { localStorage.setItem("xdiary.pin.lastSuccess", "1"); } catch (e) {}
      $("pin-error").classList.add("hidden");
      $("pin-input").value = "";
      if (!Api.config.token()) { openOnboarding(); return; }
      afterAuth();
    }, function (e) { console.error("unlock/verifyPin:", e); showPinError(); });
  }

  // ---- журнал ----
  // FE-041: три состояния участника — имя / «удалённый партнёр» (deletedAt известен) /
  // «участник недоступен» (id есть, имени нет: гонка или удалённый, скрытый из списка).
  function recordPartnerLabel(r) {
    if (!r) return "";
    if (r.partnerDeleted) return "👤 удалённый партнёр";
    if (r.partner) return "👤 " + esc(r.partner);
    if (r.partnerId) return "👤 участник недоступен";
    return "";
  }

  function renderJournal() {
    clearLoadError("view-journal");
    DB.getAllRecords().then(function (records) {
      records.sort(function (a, b) { return (b.startedAt || "").localeCompare(a.startedAt || ""); });
      var list = $("journal-list");
      list.innerHTML = "";
      $("journal-empty").classList.toggle("hidden", records.length > 0);

      records.forEach(function (r) {
        var card = document.createElement("button");
        card.type = "button";
        card.className = "record-card";

        var meta = [];
        var pl = recordPartnerLabel(r);
        if (pl) meta.push(pl);
        if (r.place) meta.push("📍 " + esc(r.place));
        meta.push("⏱ " + (r.durationMin || 0) + " мин");
        var org = (r.orgasmsMe || 0) + (r.orgasmsPartner || 0);

        var posHtml = "";
        if (r.positions && r.positions.length) {
          posHtml = '<div class="record-chips">' + r.positions.map(function (p) {
            return '<span class="chip-mini">' + esc(p) + "</span>";
          }).join("") + "</div>";
        }
        var marks = [];
        (r.costumes || []).forEach(function (x) { marks.push('<span class="chip-mini">🧥 ' + esc(x) + "</span>"); });
        (r.toys || []).forEach(function (x) { marks.push('<span class="chip-mini">🧸 ' + esc(x) + "</span>"); });
        (r.fantasies || []).forEach(function (x) { marks.push('<span class="chip-mini">✨ ' + esc(x) + "</span>"); });
        (r.tags || []).forEach(function (x) { marks.push('<span class="chip-mini tag">#' + esc(x) + "</span>"); });
        var marksHtml = marks.length ? '<div class="record-chips">' + marks.join("") + "</div>" : "";

        card.innerHTML =
          '<div class="record-card-top">' +
            '<span class="record-date">' +
              (r.garmin ? '<span class="garmin-badge">⌚</span>' : "") +
              esc(fmtDateTime(r.startedAt)) +
            "</span>" +
            '<span class="record-org">' + (org ? "💗 " + org : "") + "</span>" +
          "</div>" +
          '<div class="record-meta">' + meta.join(" · ") + "</div>" +
          posHtml + marksHtml;

        card.addEventListener("click", function () { openDetail(r.id); });
        list.appendChild(card);
      });

      var places = new Set();
      records.forEach(function (r) { if (r.place) places.add(r.place); });
      fillDatalist("place-suggest", places);
    }).catch(function (e) {
      console.error("renderJournal:", e);
      // FE-051: «Пока пусто» рядом с ошибкой — противоречие: пустой список не означает «нет записей»
      if ($("journal-empty")) $("journal-empty").classList.add("hidden");
      showLoadError("view-journal", "journal-list",
        "Не удалось загрузить журнал. Проверьте связь и нажмите «Повторить».", renderJournal);
    });
  }

  // ---- визард ----
  // FE-055: черновик акта в localStorage — чтобы обрыв сети/5xx не стирал введённый текст.
  var RECORD_DRAFT_KEY = "xdiary.recordDraft";
  function readRecordDraft() {
    try {
      var raw = localStorage.getItem(RECORD_DRAFT_KEY);
      if (!raw) return null;
      var d = JSON.parse(raw);
      if (!d || !d.rec) return null;
      // FE-055: старый черновик не подсовываем — иначе через сутки «восстановление» удивляет
      var MAX_AGE_MS = 6 * 3600000;
      if (d.savedAt) {
        var t = Date.parse(d.savedAt);
        if (!isNaN(t) && (Date.now() - t) > MAX_AGE_MS) {
          try { localStorage.removeItem(RECORD_DRAFT_KEY); } catch (e) {}
          return null;
        }
      }
      return d;
    } catch (e) { return null; }
  }
  function writeRecordDraft(rec, id) {
    try {
      localStorage.setItem(RECORD_DRAFT_KEY, JSON.stringify({ rec: rec, id: id || (rec && rec.id) || null, savedAt: new Date().toISOString() }));
    } catch (e) {}
  }
  function patchRecordDraftId(id) {
    var d = readRecordDraft();
    if (!d) return;
    d.id = id;
    if (d.rec) d.rec.id = id;
    try { localStorage.setItem(RECORD_DRAFT_KEY, JSON.stringify(d)); } catch (e) {}
  }
  function clearRecordDraft() {
    try { localStorage.removeItem(RECORD_DRAFT_KEY); } catch (e) {}
  }
  function newDraft() {
    return {
      startedAt: toInputValue(new Date()), partner: "", place: "",
      positions: [], tags: [], costumes: [], toys: [], fantasies: [],
      durationMin: 0, orgasmsMe: 0, orgasmsPartner: 0,
      orgasmMeType: [], orgasmPartnerType: [], orgasmMeRating: 0, orgasmPartnerRating: 0,
      contraceptives: [], contraceptiveCount: 0,
      partnerTouched: false, garmin: false, garminId: ""
    };
  }

  // FE-044: признак «данные могли устареть» — только когда данные пришли из кэша и он старше порога.
  // Живёт ВНУТРИ вьюхи (id/класс наблюдаемы спекой), свежие данные признака не дают.
  var STALE_AFTER_HOURS_UI = 24;
  function staleText(ageMs) {
    if (ageMs === null || ageMs === undefined) return "данные могли устареть";
    var h = Math.floor(ageMs / 3600000);
    if (h < 1) return "данные могли устареть — меньше часа с синхронизации";
    return "данные могли устареть — синхронизированы " + h + " ч назад";
  }
  // FE-051: при 5xx/сетевой ошибке и пустом кэше экран раньше оставался молча пустым —
  // пользователь не понимал, что данные не загрузились. Теперь видимый блок с «Повторить».
  function clearLoadError(viewId) {
    var host = document.getElementById(viewId);
    if (!host) return;
    var old = host.querySelector(".load-error");
    if (old && old.parentNode) old.parentNode.removeChild(old);
  }
  function showLoadError(viewId, listId, message, retry) {
    var host = document.getElementById(viewId);
    if (!host) return;
    clearLoadError(viewId);
    var box = document.createElement("div");
    box.className = "load-error";
    box.setAttribute("role", "alert");
    var p = document.createElement("p");
    p.className = "load-error-text";
    p.textContent = message;
    var btn = document.createElement("button");
    btn.type = "button";
    btn.className = "btn";
    btn.textContent = "Повторить";
    btn.addEventListener("click", function () {
      clearLoadError(viewId);
      if (typeof retry === "function") retry();
    });
    box.appendChild(p);
    box.appendChild(btn);
    // Вставляем рядом со списком (внутри .content), а не в начало секции — иначе блок
    // оказался бы НАД appbar и выглядел как чужая шапка.
    var list = listId ? document.getElementById(listId) : null;
    if (list && list.parentNode) {
      list.parentNode.insertBefore(box, list);
      return;
    }
    // FE-055: у визарда списка нет — блок кладём внутрь .content, а не над appbar
    var content = host.querySelector ? host.querySelector(".content") : null;
    if (content) content.insertBefore(box, content.firstChild);
    else host.insertBefore(box, host.firstChild);
  }
  function showStaleNote(viewId, kinds) {
    var host = document.getElementById(viewId);
    if (!host) return;
    var worst = null;
    (kinds || []).forEach(function (k) {
      var st = (typeof DB.readFreshness === "function") ? DB.readFreshness(k) : null;
      if (!st || !st.fromCache) return;
      var age = st.ageMs;
      var stale = (age === null || age === undefined) || age > STALE_AFTER_HOURS_UI * 3600000;
      if (!stale) return;
      if (!worst || (age !== null && age !== undefined && (worst.ageMs === null || age > worst.ageMs))) worst = st;
    });
    var old = host.querySelector(".stale-note");
    if (!worst) { if (old && old.parentNode) old.parentNode.removeChild(old); return; }
    var el = old;
    if (!el) {
      el = document.createElement("div");
      el.id = "stale-note";
      el.className = "stale-note";
      el.setAttribute("role", "status");
      el.style.cssText = "margin:8px 0;padding:8px 10px;border-radius:10px;background:#4a3a12;color:#fff;" +
        "font:13px/1.3 system-ui,sans-serif;";
      host.appendChild(el);
    }
    el.textContent = staleText(worst.ageMs);
  }

  // FE-043 / read-paths.md §3 п.1: молчаливый catch запрещён — сбой чтения обязан быть виден.
  var readErrorEl = null;
  function showReadError(text) {
    console.error("read-path:", text);
    // видимый сигнал и для пользователя, и для спеки (она ищет текст в #toast/#view-wizard)
    try { toast(text, 6000); } catch (e) {}
    if (!readErrorEl) {
      readErrorEl = document.createElement("div");
      readErrorEl.className = "read-error";
      readErrorEl.setAttribute("role", "alert");
      readErrorEl.style.cssText = "position:fixed;left:12px;right:12px;top:12px;z-index:70;padding:10px 12px;" +
        "border-radius:12px;background:#7f1d1d;color:#fff;font:14px/1.3 system-ui,sans-serif;" +
        "box-shadow:0 6px 24px rgba(0,0,0,.35);";
      var b = document.createElement("button");
      b.type = "button";
      b.textContent = "\u00d7";
      b.setAttribute("aria-label", "\u0417\u0430\u043a\u0440\u044b\u0442\u044c");
      b.style.cssText = "float:right;border:0;background:transparent;color:#fff;font:16px/1 inherit;cursor:pointer;";
      b.addEventListener("click", function () { hideReadError(); });
      readErrorEl.appendChild(b);
      var span = document.createElement("span");
      span.textContent = text;
      readErrorEl.appendChild(span);
      var host = document.getElementById("view-wizard");
      (host && host.classList.contains("hidden") === false ? host : document.body).appendChild(readErrorEl);
    } else {
      var s = readErrorEl.children[readErrorEl.children.length - 1];
      if (s) s.textContent = text;
    }
  }
  function hideReadError() {
    if (readErrorEl && readErrorEl.parentNode) readErrorEl.parentNode.removeChild(readErrorEl);
    readErrorEl = null;
  }

  // FE-015: НЕ кэшируем (правило PO) — один getAllJournalData на открытие, данные идут в шаги параметром
  // FE-014/015: данные визарда — партнёры+журнал (шаги), recent/places — лёгкие MV вместо клиентского скана
  // @TL 2026-11-11: 12.5 с падения == прежний лимит 12 000 мс, то есть визард закрывался
  // своим таймаутом уже ПОСЛЕ того, как UI-шаг теста (10 с) истёк. Держим лимиты ниже
  // бюджета шага: 5 с на источник, 8 с на набор — экран открывается и называет виновника.
  var WIZ_TIMEOUT_MS = 5000;      // одна загрузка
  var WIZ_TOTAL_TIMEOUT_MS = 8000; // весь набор
  var WIZ_TIMEOUT = { __wizTimeout: true };
  function loadWizardData() {
    var failed = [];
    // P0 (smoke-front 2026-11-07): без таймаутов зависший запрос оставлял визард закрытым
    // навсегда — тест видел timedOut вместо экрана. Теперь каждый источник ограничен 6 с,
    // а весь набор — 12 с; таймаут отмечается в readError как причина, а не как «пусто».
    function src(promise, label, fallback) {
      return withTimeout(promise, WIZ_TIMEOUT_MS, WIZ_TIMEOUT).then(function (v) {
        if (v === WIZ_TIMEOUT) { failed.push(label + " (таймаут)"); return fallback; }
        return v;
      }, function () { failed.push(label); return fallback; });
    }
    return withTimeout(Promise.all([
      src(DB.getAllPartners(), "партнёры", []),
      src(Api.journal.recent(), "последняя запись", null),
      src(Api.journal.places(), "места", []),
      src(DB.getAllCatalog(), "каталог", [])
    ]), WIZ_TOTAL_TIMEOUT_MS, null).then(function (res) {
      if (!res) {
        failed.push("набор данных (таймаут)");
        return { partners: [], recent: {}, places: [], catalog: [], readError: failed };
      }
      return { partners: res[0], recent: res[1] || {}, places: res[2] || [], catalog: res[3] || [], readError: failed };
    }, function () {
      return { partners: res[0], recent: res[1] || {}, places: res[2] || [], catalog: res[3] || [], readError: failed };
    }, function (e) {
      failed.push("журнал");
      return { partners: [], recent: {}, places: [], catalog: [], readError: failed, readFailed: e };
    });
  }
  function reopenWizard() {
    loadWizardData().then(function (data) { showView("wizard"); renderWizard(data); reportReadFailure(data); showStaleNote("view-wizard", ["partners", "catalog"]); })
      .catch(function (e) { openWizardDegraded(e); });
  }
  // FE-043: видимая ошибка вместо молчаливой пустоты; данные не подставляются
  function reportReadFailure(data) {
    if (data && data.readError && data.readError.length) {
      showReadError("Не удалось загрузить: " + data.readError.join(", ") + ". Данные могут быть неполными.");
      return true;
    }
    hideReadError();
    return false;
  }
  function openWizardDegraded(e) {
    draft = newDraft();
    showView("wizard");
    renderWizard({ partners: [], recent: {}, places: [], catalog: [], readError: ["данные"] });
    showStaleNote("view-wizard", ["partners", "catalog"]);
    showReadError("Не удалось загрузить данные визарда: " + (e && e.message ? e.message : "ошибка") + ". Данные могут быть неполными.");
  }

  function openWizard(id) {
    // FE-055: если есть несохранённый черновик — восстанавливаем его, а не начинаем с нуля
    if (!id) {
      var saved = readRecordDraft();
      if (saved && saved.rec) {
        draft = newDraft();
        Object.keys(saved.rec).forEach(function (k) { draft[k] = saved.rec[k]; });
        if (saved.id) draft.id = saved.id;
        wizardStep = 0;
        loadWizardData().then(function (data) {
          showView("wizard");
          renderWizard(data);
          // FE-055: путь восстановления обязан вести себя как обычное открытие —
          // иначе не рисуется бейдж «данные могли устареть» (упала спека stale-note).
          reportReadFailure(data);
          showStaleNote("view-wizard", ["partners", "catalog"]);
          toast("Черновик восстановлен", 4000);
        }).catch(function (e) {
          console.error("openWizard/restore:", e);
          draft = newDraft();
          openWizardDegraded(e);
        });
        return;
      }
    }
    editingId = id || null;
    wizardStep = id ? STEPS.length - 1 : 0;
    Promise.all([loadWizardData(), id ? DB.getRecord(id) : Promise.resolve(null)]).then(function (res) {
      var data = res[0], r = res[1];
      if (id && !r) return;
      if (id) {
        draft = {
          startedAt: r.startedAt || toInputValue(new Date()),
          partner: r.partner || "", place: r.place || "",
          positions: (r.positions || []).slice(), tags: (r.tags || []).slice(),
          costumes: (r.costumes || []).slice(), toys: (r.toys || []).slice(),
          fantasies: (r.fantasies || []).slice(),
          durationMin: r.durationMin || 0, orgasmsMe: r.orgasmsMe || 0,
          orgasmsPartner: r.orgasmsPartner || 0,
          orgasmMeType: (Array.isArray(r.orgasmMeType) ? r.orgasmMeType.slice() : (r.orgasmMeType ? [String(r.orgasmMeType)] : [])),
          orgasmPartnerType: (Array.isArray(r.orgasmPartnerType) ? r.orgasmPartnerType.slice() : (r.orgasmPartnerType ? [String(r.orgasmPartnerType)] : [])),
          orgasmMeRating: r.orgasmMeRating || 0, orgasmPartnerRating: r.orgasmPartnerRating || 0,
          contraceptives: (r.contraceptives || []).slice(), contraceptiveCount: r.contraceptiveCount || 0,
          partnerTouched: true, garmin: !!r.garmin, garminId: r.garminId || ""
        };
      } else {
        draft = newDraft();
        draft.partner = (data.recent.lastPartner && data.recent.lastPartner.name) || "";
        draft.place = data.recent.lastPlace || "";
        // FE-014: диагностика подстановки — прогон должен объяснять пустое предзаполнение сам.
        console.log("FE-014 prefill: partner=" + JSON.stringify(draft.partner) +
          " (lastPartner: " + (data.recent.lastPartner ? "есть" : "нет") + ")" +
          ", place=" + JSON.stringify(draft.place) +
          ", partners=" + ((data.partners || []).length) +
          ", в списке=" + ((data.partners || []).some(function (p) { return p.name === draft.partner; }) ? "да" : "нет"));
      }
      showView("wizard");
      renderWizard(data);
      reportReadFailure(data);
      showStaleNote("view-wizard", ["partners", "catalog"]);
    }).catch(function (e) { openWizardDegraded(e); });
  }

  function renderWizard(data) {
    $("wizard-title").textContent = editingId ? "Запись" : "Новая запись";

    var prog = $("wizard-progress");
    prog.innerHTML = "";
    STEPS.forEach(function (s, i) {
      var d = document.createElement("button");
      d.type = "button";
      d.className = "progress-dot" + (i === wizardStep ? " active" : "") + (i < wizardStep ? " done" : "");
      d.title = s;
      (function (idx) {
        d.addEventListener("click", function () { wizardStep = idx; renderWizard(data); });
      })(i);
      prog.appendChild(d);
    });

    var body = $("wizard-body");
    body.innerHTML = "";
    renderStep(body, data);

    var isLast = wizardStep === STEPS.length - 1;
    $("btn-wizard-prev").classList.toggle("hidden", wizardStep === 0);
    $("btn-wizard-next").classList.toggle("hidden", isLast);
    $("btn-wizard-save").classList.toggle("hidden", !isLast);
    $("btn-wizard-delete").classList.toggle("hidden", !(isLast && editingId));

    // FE-015: кнопки визарда держат актуальные данные (без хранения между перерисовками)
    $("btn-wizard-prev").onclick = function () { if (wizardStep > 0) { wizardStep--; renderWizard(data); } };
    $("btn-wizard-next").onclick = function () {
      if (wizardStep === 0 && !draft.startedAt) { toast("Укажите дату и время"); return; }
      if (wizardStep === 6 && (!draft.durationMin || draft.durationMin < 1)) { toast("Укажите длительность"); return; }
      if (wizardStep < STEPS.length - 1) { wizardStep++; renderWizard(data); }
    };
    $("btn-wizard-save").onclick = function () { saveWizard(data); };
    $("btn-wizard-delete").onclick = function () { deleteFromWizard(data); };
  }

  function renderStep(body, data) {
    switch (wizardStep) {
      case 0: stepDate(body); break;
      case 1: stepPartner(body, data); break;
      case 2: stepPlace(body, data); break;
      case 3: stepPositions(body, data); break;
      case 4: stepMarks(body, data); break;
      case 5: stepContraception(body, data); break;
      case 6: stepDuration(body); break;
      case 7: stepOrgasms(body, data); break;
      case 8: stepSummary(body); break;
    }
  }

  function stepDate(body) {
    body.innerHTML =
      '<div class="step-label">Когда это было?</div>' +
      '<input type="datetime-local" id="w-startedAt" value="' + esc(draft.startedAt) + '">';
    $("w-startedAt").addEventListener("input", function (e) { draft.startedAt = e.target.value; });
  }

  function stepPartner(body, data) {
    var partners = data.partners;
    body.innerHTML =
      '<div class="step-label">С кем?</div>' +
      '<div class="partner-grid" id="w-partner-grid"></div>' +
      '<div class="field">' +
        '<input type="text" id="w-partner-custom" list="partner-suggest" placeholder="Или введите имя" autocomplete="off">' +
      "</div>" +
      '<button type="button" class="btn" id="w-partner-none">Без партнёра</button>';

    var grid = $("w-partner-grid");
    // FE-014: если предзаполнение пришло из recent, а партнёра в списке нет (мягко удалён
    // или проекция отстала), показываем его отдельной выбранной карточкой, а не теряем.
    var knownNames = {};
    partners.forEach(function (p) { knownNames[p.name] = true; });
    if (draft.partner && !knownNames[draft.partner]) {
      var legacy = document.createElement("button");
      legacy.type = "button";
      legacy.className = "partner-card selected";
      legacy.innerHTML = '<span class="avatar avatar-initial">' + esc(String(draft.partner).slice(0, 1)) +
        '</span><span>' + esc(draft.partner) + ' <small>· нет в списке</small></span>';
      legacy.addEventListener("click", function () { draft.partner = draft.partner; stepPartner(body, data); });
      grid.appendChild(legacy);
    }
    partners.forEach(function (p) {
      var c = document.createElement("button");
      c.type = "button";
      c.className = "partner-card" + (p.name === draft.partner ? " selected" : "");
      c.innerHTML = avatarHtml(p) + "<span>" + esc(p.name) + "</span>";
      c.addEventListener("click", function () {
        draft.partner = p.name;
        draft.partnerTouched = true;
        stepPartner(body, data);
      });
      grid.appendChild(c);
    });
    var add = document.createElement("button");
    add.type = "button";
    add.className = "partner-card partner-card-add";
    add.innerHTML = '<span class="avatar avatar-initial">＋</span><span>Добавить</span>';
    add.addEventListener("click", function () { partnerEditReturn = "wizard"; openPartnerEdit(null); });
    grid.appendChild(add);

    var inCatalog = partners.some(function (p) { return p.name === draft.partner; });
    var custom = $("w-partner-custom");
    custom.value = (draft.partner && !inCatalog) ? draft.partner : "";
    custom.addEventListener("input", function (e) {
      draft.partner = e.target.value.trim();
      draft.partnerTouched = true;
    });
    $("w-partner-none").addEventListener("click", function () {
      draft.partner = "";
      draft.partnerTouched = true;
      stepPartner(body, data);
    });

    var names = new Set();
    partners.forEach(function (p) { names.add(p.name); });
    if (data.recent && data.recent.lastPartner && data.recent.lastPartner.name) names.add(data.recent.lastPartner.name);
    fillDatalist("partner-suggest", names);
  }

  function stepPlace(body, data) {
    var places = data.places || [];
    body.innerHTML =
      '<div class="step-label">Где?</div>' +
      '<div class="chips-grid" id="w-place-grid"></div>' +
      '<div class="field" style="margin-top:16px">' +
        '<input type="text" id="w-place" list="place-suggest" placeholder="Своё место" autocomplete="off">' +
      "</div>";

    var grid = $("w-place-grid");
    places.forEach(function (p) {
      var b = document.createElement("button");
      b.type = "button";
      b.className = "chip-toggle" + (draft.place === p ? " on" : "");
      b.textContent = p;
      b.addEventListener("click", function () {
        draft.place = (draft.place === p) ? "" : p;
        stepPlace(body, data);
      });
      grid.appendChild(b);
    });

    var input = $("w-place");
    input.value = draft.place;
    input.addEventListener("input", function (e) { draft.place = e.target.value.trim(); });
    input.addEventListener("keydown", function (e) {
      if (e.key === "Enter") {
        e.preventDefault();
        var v = input.value.trim();
        if (v) { draft.place = v; stepPlace(body, data); }
      }
    });
  }

  function stepPositions(body, data) {
    var all = POSITIONS.concat((data.recent.lastPositions || []).filter(function (p) { return POSITIONS.indexOf(p) === -1; }));
    body.innerHTML =
      '<div class="step-label">Позы</div>' +
      '<div class="chips-grid" id="w-pos-grid"></div>' +
      '<div class="field" style="margin-top:16px">' +
        '<input type="text" id="w-pos-custom" placeholder="Своя поза" autocomplete="off">' +
      "</div>";

    var grid = $("w-pos-grid");
    all.forEach(function (p) {
      var b = document.createElement("button");
      b.type = "button";
      b.className = "chip-toggle" + (draft.positions.indexOf(p) !== -1 ? " on" : "");
      b.textContent = p;
      b.addEventListener("click", function () {
        var i = draft.positions.indexOf(p);
        if (i !== -1) draft.positions.splice(i, 1); else draft.positions.push(p);
        stepPositions(body, data);
      });
      grid.appendChild(b);
    });

    var custom = $("w-pos-custom");
    custom.addEventListener("keydown", function (e) {
      if (e.key === "Enter") {
        e.preventDefault();
        var v = custom.value.trim();
        if (v && draft.positions.indexOf(v) === -1) draft.positions.push(v);
        custom.value = "";
        stepPositions(body, data);
      }
    });
  }

  // ---- аксессуары (костюмы / игрушки / фантазии / теги) ----
  function stepMarks(body, data) {
    Promise.resolve(data.catalog || []).then(function (items) {
      body.innerHTML = '<div class="step-label">Аксессуары</div>';

      var kinds = [
        { key: "costume", label: "Костюмчики" },
        { key: "toy", label: "Игрушки" },
        { key: "fantasy", label: "Реализованные фантазии" }
      ];
      kinds.forEach(function (k) {
        var field = KIND_FIELD[k.key];
        var grp = document.createElement("div");
        grp.className = "marks-group";
        grp.innerHTML =
          '<div class="marks-group-title">' + k.label +
            ' <button type="button" class="chip-add" data-kind="' + k.key + '">＋</button></div>' +
          '<div class="chips-grid"></div>';
        body.appendChild(grp);

        var grid = grp.querySelector(".chips-grid");
        var list = items.filter(function (it) { return it.kind === k.key; });
        list.forEach(function (it) {
          var b = document.createElement("button");
          b.type = "button";
          b.className = "chip-toggle" + (draft[field].indexOf(it.name) !== -1 ? " on" : "");
          b.textContent = it.name;
          b.addEventListener("click", function () {
            var arr = draft[field];
            var i = arr.indexOf(it.name);
            if (i !== -1) arr.splice(i, 1); else arr.push(it.name);
            stepMarks(body, data);
          });
          grid.appendChild(b);
        });
        if (!list.length) {
          var hint = document.createElement("span");
          hint.className = "muted";
          hint.textContent = "Пока пусто";
          grid.appendChild(hint);
        }
        grp.querySelector(".chip-add").addEventListener("click", function () {
          catalogEditReturn = "wizard";
          openCatalogEdit(null, k.key);
        });
      });

      // теги (свободные)
      var tags = document.createElement("div");
      tags.className = "marks-group";
      tags.innerHTML =
        '<div class="marks-group-title">Теги</div>' +
        '<div class="chips-grid" id="w-tag-grid"></div>' +
        '<input type="text" id="w-tag-custom" placeholder="Свой тег" autocomplete="off">';
      body.appendChild(tags);

      var set = (data.recent.lastTags || []).slice();
      var grid = $("w-tag-grid");
      set.forEach(function (t) {
        var b = document.createElement("button");
        b.type = "button";
        b.className = "chip-toggle" + (draft.tags.indexOf(t) !== -1 ? " on" : "");
        b.textContent = "#" + t;
        b.addEventListener("click", function () {
          var i = draft.tags.indexOf(t);
          if (i !== -1) draft.tags.splice(i, 1); else draft.tags.push(t);
          stepMarks(body, data);
        });
        grid.appendChild(b);
      });
      var custom = $("w-tag-custom");
      custom.addEventListener("keydown", function (e) {
        if (e.key === "Enter") {
          e.preventDefault();
          var v = custom.value.trim();
          if (v && draft.tags.indexOf(v) === -1) draft.tags.push(v);
          custom.value = "";
          stepMarks(body, data);
        }
      });
    });
  }

  function stepContraception(body, data) {
    Promise.resolve(data.catalog || []).then(function (items) {
      var used = (data.recent.lastContraceptives || []).slice();
      var contra = items.filter(function (it) { return it.kind === "contraception" && !it.archived; });
      contra.sort(function (a, b) {
        var ia = used.indexOf(a.name), ib = used.indexOf(b.name);
        if (ia === -1 && ib === -1) return 0;
        if (ia === -1) return 1;
        if (ib === -1) return -1;
        return ia - ib;
      });
      var chips = contra.map(function (it) {
        return '<button type="button" class="chip-toggle contraception-tally" data-cname="' + esc(it.name) + '">' + esc(it.name) + "</button>";
      }).join("");
      body.innerHTML =
        '<div class="step-label">Контрацепция</div>' +
        '<div class="orgasm-block">' +
          '<div class="orgasm-head"><span>Использовано</span>' +
            '<span class="orgasm-count" data-cnt="contra">' + draft.contraceptiveCount + "</span>" +
            '<button type="button" class="orgasm-reset" data-rcnt="contra" title="Сбросить">↺</button>' +
          "</div>" +
          (chips ? '<div class="chips-grid orgasm-types">' + chips + "</div>" : '<p class="muted">Нет средств — добавьте в Каталоге (вкладка «Контрацепция»).</p>') +
        "</div>";

      body.querySelectorAll(".contraception-tally").forEach(function (b) {
        b.addEventListener("click", function () {
          var nm = b.getAttribute("data-cname");
          b.classList.add("firing");
          setTimeout(function () {
            b.classList.remove("firing");
            draft.contraceptiveCount = (draft.contraceptiveCount || 0) + 1;
            var arr = draft.contraceptives || [];
            if (arr.indexOf(nm) === -1) arr.push(nm);
            draft.contraceptives = arr;
            var el = body.querySelector('[data-cnt="contra"]');
            if (el) el.textContent = draft.contraceptiveCount;
          }, 600);
        });
      });
      body.querySelectorAll(".orgasm-reset").forEach(function (b) {
        b.addEventListener("click", function () {
          draft.contraceptiveCount = 0;
          draft.contraceptives = [];
          var el = body.querySelector('[data-cnt="contra"]');
          if (el) el.textContent = "0";
        });
      });
    });
  }

  function stepDuration(body) {
    body.innerHTML =
      '<div class="step-label">Сколько длилось?</div>' +
      '<div class="chips-grid" id="w-dur-grid"></div>' +
      '<div class="field" style="margin-top:16px">' +
        '<input type="number" id="w-dur-custom" min="1" inputmode="numeric" placeholder="Своё значение, мин">' +
      "</div>";

    var grid = $("w-dur-grid");
    DURATION_PRESETS.forEach(function (d) {
      var b = document.createElement("button");
      b.type = "button";
      b.className = "chip-toggle" + (draft.durationMin === d ? " on" : "");
      b.textContent = d + " мин";
      b.addEventListener("click", function () { draft.durationMin = d; stepDuration(body); });
      grid.appendChild(b);
    });

    var custom = $("w-dur-custom");
    var presetSelected = DURATION_PRESETS.indexOf(draft.durationMin) !== -1;
    custom.value = (draft.durationMin && !presetSelected) ? draft.durationMin : "";
    custom.addEventListener("input", function (e) {
      var v = parseInt(e.target.value, 10);
      draft.durationMin = isNaN(v) ? 0 : v;
    });
  }

  function stepperHtml(key, label, val) {
    return '<div class="stepper-row">' +
      '<span class="stepper-label">' + label + "</span>" +
      '<button type="button" class="stepper-btn" data-act="minus" data-key="' + key + '">−</button>' +
      '<span class="stepper-val" data-val="' + key + '">' + val + "</span>" +
      '<button type="button" class="stepper-btn" data-act="plus" data-key="' + key + '">+</button>' +
    "</div>";
  }

  var ORGASM_TYPES = {
    male: ["обычный", "простатический"],
    female: ["клиторальный", "вагинальный"]
  };

  function orgasmTallyChips(key, gender) {
    var types = ORGASM_TYPES[gender] || ORGASM_TYPES.female;
    return types.map(function (t) {
      return '<button type="button" class="chip-toggle orgasm-tally" data-okey="' + key + '" data-otype="' + esc(t) + '">' + esc(t) + "</button>";
    }).join("");
  }

  function orgasmStars(key) {
    var rating = key === "me" ? draft.orgasmMeRating : draft.orgasmPartnerRating;
    var html = "";
    for (var i = 1; i <= 5; i++) {
      html += '<button type="button" class="star' + (rating >= i ? " on" : "") +
        '" data-okey="' + key + '" data-orating="' + i + '">' + (rating >= i ? "★" : "☆") + "</button>";
    }
    return '<div class="orgasm-stars">' + html + "</div>";
  }

  function stepOrgasms(body, data) {
    Promise.resolve(data.partners || []).then(function (partners) {
      var p = null;
      partners.forEach(function (x) { if (!p && x.name === draft.partner) p = x; });
      var partnerLabel = p
        ? avatarHtml(p) + "<span>" + esc(p.name) + "</span>"
        : (draft.partner ? esc(draft.partner) : "Партнёр");
      var pGender = p ? (p.gender || "female") : "female";

      body.innerHTML =
        '<div class="step-label">Оргазмы</div>' +
        '<div class="orgasm-block">' +
          '<div class="orgasm-head"><span>Я</span>' +
            '<span class="orgasm-count" data-count="me">' + draft.orgasmsMe + "</span>" +
            '<button type="button" class="orgasm-reset" data-rkey="me" title="Сбросить">↺</button>' +
          "</div>" +
          '<div class="chips-grid orgasm-types">' + orgasmTallyChips("me", myGender) + "</div>" +
          orgasmStars("me") +
        "</div>" +
        '<div class="orgasm-block">' +
          '<div class="orgasm-head orgasm-partner">' + partnerLabel +
            '<span class="orgasm-count" data-count="partner">' + draft.orgasmsPartner + "</span>" +
            '<button type="button" class="orgasm-reset" data-rkey="partner" title="Сбросить">↺</button>' +
          "</div>" +
          '<div class="chips-grid orgasm-types">' + orgasmTallyChips("partner", pGender) + "</div>" +
          orgasmStars("partner") +
        "</div>";

      body.querySelectorAll(".orgasm-tally").forEach(function (b) {
        b.addEventListener("click", function () {
          var key = b.getAttribute("data-okey");
          var t = b.getAttribute("data-otype");
          var countProp = key === "me" ? "orgasmsMe" : "orgasmsPartner";
          var typeProp = key === "me" ? "orgasmMeType" : "orgasmPartnerType";
          b.classList.add("firing");
          setTimeout(function () {
            b.classList.remove("firing");
            draft[countProp] = Math.min(99, (draft[countProp] || 0) + 1);
            var arr = draft[typeProp] || [];
            if (arr.indexOf(t) === -1) arr.push(t);
            draft[typeProp] = arr;
            var el = body.querySelector('[data-count="' + key + '"]');
            if (el) el.textContent = draft[countProp];
          }, 600);
        });
      });
      body.querySelectorAll(".orgasm-reset").forEach(function (b) {
        b.addEventListener("click", function () {
          var key = b.getAttribute("data-rkey");
          var countProp = key === "me" ? "orgasmsMe" : "orgasmsPartner";
          var typeProp = key === "me" ? "orgasmMeType" : "orgasmPartnerType";
          draft[countProp] = 0;
          draft[typeProp] = [];
          var el = body.querySelector('[data-count="' + key + '"]');
          if (el) el.textContent = "0";
        });
      });
      body.querySelectorAll("[data-orating]").forEach(function (b) {
        b.addEventListener("click", function () {
          var key = b.getAttribute("data-okey");
          var r = parseInt(b.getAttribute("data-orating"), 10);
          var prop = key === "me" ? "orgasmMeRating" : "orgasmPartnerRating";
          draft[prop] = (draft[prop] === r) ? 0 : r;
          stepOrgasms(body, data);
        });
      });
    });
  }

  function fmtOrg(type, rating) {
    var t = Array.isArray(type) ? type.join(", ") : (type || "");
    if (!t && !rating) return "";
    var s = " (" + t;
    if (rating) s += (t ? ", " : "") + rating + "/5";
    return s + ")";
  }

  function stepSummary(body) {
    var rows = [
      ["Дата", fmtDateTime(draft.startedAt)],
      ["Партнёр", draft.partner || "—"],
      ["Место", draft.place || "—"],
      ["Позы", draft.positions.join(", ") || "—"],
      ["Костюмы", draft.costumes.join(", ") || "—"],
      ["Игрушки", draft.toys.join(", ") || "—"],
      ["Фантазии", draft.fantasies.join(", ") || "—"],
      ["Контрацепция", (draft.contraceptiveCount > 0) ? (draft.contraceptives || []).join(", ") + " ×" + draft.contraceptiveCount : "—"],
      ["Теги", draft.tags.map(function (t) { return "#" + t; }).join(", ") || "—"],
      ["Длительность", (draft.durationMin || 0) + " мин"],
      ["Оргазмы", "Я: " + draft.orgasmsMe + fmtOrg(draft.orgasmMeType, draft.orgasmMeRating) +
        ", партнёр: " + draft.orgasmsPartner + fmtOrg(draft.orgasmPartnerType, draft.orgasmPartnerRating)]
    ];
    body.innerHTML =
      '<div class="step-label">Всё верно?</div>' +
      '<div class="summary">' +
      rows.map(function (r) {
        return '<div class="summary-row"><span>' + r[0] + '</span><span class="summary-val">' + esc(r[1]) + "</span></div>";
      }).join("") +
      "</div>";
  }

  // FE-055: как только запись создана — фиксируем id в черновике (повтор не создаст дубль).
  DB.onRecordCreated = function (id) { patchRecordDraftId(id); };

  function saveWizard(data) {
    if (!draft.startedAt) { toast("Укажите дату и время"); wizardStep = 0; renderWizard(data); return; }
    if (!draft.durationMin || draft.durationMin < 1) { toast("Укажите длительность"); wizardStep = 6; renderWizard(data); return; }
    var nowIso = new Date().toISOString();
    function apply(rec) {
      rec.startedAt = draft.startedAt;
      rec.durationMin = draft.durationMin;
      rec.partner = draft.partner;
      rec.place = draft.place;
      rec.positions = draft.positions.slice();
      rec.tags = draft.tags.slice();
      rec.costumes = draft.costumes.slice();
      rec.toys = draft.toys.slice();
      rec.fantasies = draft.fantasies.slice();
      rec.orgasmsMe = draft.orgasmsMe;
      rec.orgasmsPartner = draft.orgasmsPartner;
      rec.orgasmMeType = (draft.orgasmMeType || []).slice();
      rec.orgasmPartnerType = (draft.orgasmPartnerType || []).slice();
      rec.orgasmMeRating = draft.orgasmMeRating || 0;
      rec.orgasmPartnerRating = draft.orgasmPartnerRating || 0;
      rec.contraceptives = (draft.contraceptives || []).slice();
      rec.contraceptiveCount = draft.contraceptiveCount || 0;
      rec.garmin = !!draft.garmin;
      rec.garminId = draft.garminId || "";
      rec.updatedAt = nowIso;
      return rec;
    }
    var promise;
    if (editingId) {
      promise = DB.getRecord(editingId).then(function (ex) {
        var rec = apply(ex || {});
        rec.id = editingId;
        return DB.putRecord(rec);
      });
    } else {
      // FE-010: новый рекорд — БЕЗ id, иначе DB.putRecord уйдёт в ветку редактирования (journal.get 404)
      var rec = apply({ createdAt: nowIso });
      // FE-055: если в черновике уже есть id (прошлая попытка дошла до создания записи) —
      // продолжаем ту же запись, а не создаём вторую.
      var pending = readRecordDraft();
      if (pending && pending.id) rec.id = pending.id;
      // FE-055: черновик пишем ДО отправки — обрыв сети не должен стирать текст
      writeRecordDraft(rec, rec.id);
      promise = DB.putRecord(rec);
    }
    promise.then(function (saved) {
      // FE-055: чистим черновик только после успешной цепочки (2xx на всех шагах)
      clearRecordDraft();
      clearLoadError("view-wizard");
      toast("Сохранено");
      // FE-022: явный переход в журнал после полной цепочки (вкл. Api.journal.complete)
      showView("journal");
      renderJournal();
      return saved;
    }).catch(function (e) {
      var st = e && e.status;
      var text = apiErrorText(e, "ошибка");
      if (st === undefined || st === 0 || st >= 500) {
        // FE-055: сеть/5xx — остаёмся в визарде, черновик цел, видимая причина + «Повторить»
        console.error("saveWizard (сеть/5xx):", e);
        showLoadError("view-wizard", null,
          "Не удалось сохранить акт: " + text + ". Черновик сохранён — можно повторить.",
          function () { saveWizard(data); });
        toast("Нет связи с сервером — черновик сохранён", 6000);
        return;
      }
      // FE-055: 4xx — черновик остаётся, ошибка показывается как есть (не маскируем)
      console.error("saveWizard (4xx):", e);
      showLoadError("view-wizard", null, "Сервер отклонил акт: " + text + ". Черновик сохранён — исправьте и повторите.",
        function () { saveWizard(data); });
    });
  }

  function deleteFromWizard(data) {
    if (!editingId) return;
    confirmDialog("Удалить эту запись?").then(function (ok) {
      if (!ok) return;
      DB.deleteRecord(editingId).then(function () {
        toast("Удалено");
        showView("journal");
        renderJournal();
      });
    });
  }

  // ---- партнёры ----
  function renderPartners() {
    clearLoadError("view-partners");
    DB.getAllPartners().then(function (partners) {
      showStaleNote("view-partners", ["partners"]);
      // FE-056: пусто + «из кэша после ошибки» = назвать причину, а не показывать «нет партнёров»
      var fr = (typeof DB.readFreshness === "function") ? DB.readFreshness("partners") : null;
      if ((!partners || !partners.length) && fr && fr.fromCache && fr.error) {
        if ($("partners-empty")) $("partners-empty").classList.add("hidden");
        showLoadError("view-partners", "partners-list",
          "Не удалось загрузить партнёров: " + (fr.error.message || "ошибка") + ". Проверьте связь и нажмите «Повторить».",
          renderPartners);
        return;
      }
      var list = $("partners-list");
      list.innerHTML = "";
      $("partners-empty").classList.toggle("hidden", partners.length > 0);
      partners.forEach(function (p) {
        var c = document.createElement("button");
        c.type = "button";
        c.className = "partner-row";
        c.innerHTML =
          avatarHtml(p) +
          '<span class="partner-row-text">' +
            '<span class="partner-row-name">' + esc(p.name) + "</span>" +
            (p.notes ? '<span class="partner-row-notes">' + esc(p.notes) + "</span>" : "") +
          "</span>";
        c.addEventListener("click", function () { partnerEditReturn = "partners"; openPartnerEdit(p.id); });
        list.appendChild(c);
      });
    }).catch(function (e) {
      console.error("renderPartners:", e);
      if ($("partners-empty")) $("partners-empty").classList.add("hidden");
      showLoadError("view-partners", "partners-list",
        "Не удалось загрузить партнёров. Проверьте связь и нажмите «Повторить».", renderPartners);
    });
  }

  // FE-054/E2E add-partner: read-модель партнёров обновляется с задержкой, поэтому после
  // создания список перерисовываем несколько раз, пока новый партнёр не появится (макс ~4 с).
  // Иначе UI показывает «1 карточку», хотя POST /partners уже вернул 200 (класс «создал — не видно»).
  function renderPartnersUntil(name, tries) {
    var left = (typeof tries === "number") ? tries : 8;
    renderPartners();
    if (!name || left <= 0) return;
    setTimeout(function () {
      DB.getAllPartners().then(function (list) {
        var has = (list || []).some(function (p) { return p && p.name === name; });
        if (has) { renderPartners(); return; }
        renderPartnersUntil(name, left - 1);
      }, function () { renderPartnersUntil(name, left - 1); });
    }, 500);
  }

  function renderMyGender() {
    if ($("my-gender-male")) $("my-gender-male").classList.toggle("active", myGender === "male");
    if ($("my-gender-female")) $("my-gender-female").classList.toggle("active", myGender === "female");
  }
  function setMyGender(g) {
    myGender = g;
    DB.setMeta("myGender", g);
    renderMyGender();
  }
  function renderPartnerGender() {
    if ($("pe-gender-male")) $("pe-gender-male").classList.toggle("active", partnerEditGender === "male");
    if ($("pe-gender-female")) $("pe-gender-female").classList.toggle("active", partnerEditGender === "female");
  }

  function openPartnerEdit(id) {
    editingPartnerId = id || null;
    $("partner-edit-title").textContent = id ? "Партнёр" : "Новый партнёр";
    $("pe-name").value = "";
    $("pe-notes").value = "";
    $("pe-photo").value = "";
    $("pe-photo-preview").innerHTML = "";
    partnerEditPhotoData = "";
    partnerEditGender = "female";
    renderPartnerGender();
    $("btn-partner-delete").classList.toggle("hidden", !id);
    if (id) {
      DB.getPartner(id).then(function (p) {
        if (!p) { showView("partners"); return; }
        $("pe-name").value = p.name || "";
        $("pe-notes").value = p.notes || "";
        partnerEditPhotoData = p.photo || "";
        partnerEditGender = p.gender || "female";
        renderPartnerGender();
        if (partnerEditPhotoData) {
          $("pe-photo-preview").innerHTML = '<img class="avatar avatar-lg" src="' + partnerEditPhotoData + '" alt="">';
        }
        showView("partner-edit");
      });
    } else {
      showView("partner-edit");
    }
  }

  function savePartnerEdit() {
    var name = $("pe-name").value.trim();
    if (!name) { toast("Укажите имя"); return; }
    var wasNew = !editingPartnerId;
    var nowIso = new Date().toISOString();
    var promise;
    if (editingPartnerId) {
      promise = DB.getPartner(editingPartnerId).then(function (ex) {
        var p = ex || {};
        p.id = editingPartnerId;
        p.name = name;
        p.notes = $("pe-notes").value.trim();
        p.photo = partnerEditPhotoData;
        p.gender = partnerEditGender;
        p.updatedAt = nowIso;
        return DB.putPartner(p);
      });
    } else {
      promise = DB.putPartner({
        name: name, notes: $("pe-notes").value.trim(),
        photo: partnerEditPhotoData, gender: partnerEditGender, createdAt: nowIso, updatedAt: nowIso
      }).then(function (created) {
        // FE-033/BE-048: список партнёров фильтруется по sub, а POST /partners ClientId не ставит —
        // связываем созданного партнёра с текущим клиентом, иначе «Кто ты?» снова останется пустым
        var pid = created && (created.id || created.aggregateId);
        var cid = onbClientId || storedClientId();
        if (!pid || !cid) return created;
        var doLink = function () { return Api.partners.linkClient(pid, cid); };
        return doLink().catch(function (e) {
          var st = e && e.status;
          if (st !== 400 && st !== 404) throw e;
          return new Promise(function (res) { setTimeout(res, 200); }).then(function () {
            console.log("retry after lag: linkClient → " + st);
            return doLink();
          });
        }).then(function () { return created; }, function (e) {
          // FE-033: ошибку связи НЕ глотаем — иначе «создал, а списка нет» без причины
          console.error("linkClient after create:", e);
          partnerLinkWarning = "Партнёр создан, но не связан с вами: " + apiErrorText(e, "ошибка") + ". Нажмите «Создать партнёра» ещё раз.";
          return created;
        });
      });
    }
    promise.then(function () {
      // FE-045 (P0): предупреждение о связи НЕ отменяет навигацию — иначе пользователь
      // остаётся на форме без видимого успеха (ровно то, что ловила спека add-partner).
      var warn = partnerLinkWarning;
      partnerLinkWarning = "";
      if (partnerEditReturn === "onboarding") {
        showProfileStep();
        if (warn) setTimeout(function () { showOnbError("onb-link-error", warn); }, 0);
        return;
      }
      if (warn) toast(warn); else toast("Сохранено");
      if (partnerEditReturn === "wizard") {
        if (wasNew) { draft.partner = name; draft.partnerTouched = true; }
        reopenWizard();
      } else {
        showView("partners");
        // FE-054: новый партнёр может появиться в read-модели через 1–3 с — дорисовываем.
        renderPartnersUntil(wasNew ? name : "");
      }
    }).catch(function (e) { toast("Ошибка сохранения: " + e.message); });
  }

  function deletePartnerEdit() {
    if (!editingPartnerId) return;
    confirmDialog("Удалить партнёра?").then(function (ok) {
      if (!ok) return;
      DB.deletePartner(editingPartnerId).then(function () {
        toast("Удалено");
        if (partnerEditReturn === "wizard") { reopenWizard(); }
        else { showView("partners"); renderPartners(); }
      }).catch(function (e) { toast("Ошибка удаления: " + e.message); });
    });
  }

  // ---- каталог (костюмы / игрушки / фантазии) ----
  function renderCatalog() {
    DB.getAllCatalog().then(function (items) {
      showStaleNote("view-catalog", ["catalog"]);
      var filtered = items.filter(function (it) { return it.kind === catalogKind; });
      filtered.sort(function (a, b) { return (a.archived ? 1 : 0) - (b.archived ? 1 : 0); });
      var recPromise = catalogKind === "fantasy" ? Api.journal.fantasies().catch(function (e) { showReadError("Не удалось загрузить фантазии: " + e.message); return []; }) : Promise.resolve([]);
      recPromise.then(function (names) {
        var realized = new Set(names || []);
        var list = $("catalog-list");
        list.innerHTML = "";
        $("catalog-empty").classList.toggle("hidden", filtered.length > 0);
        filtered.forEach(function (it) {
          var c = document.createElement("button");
          c.type = "button";
          c.className = "partner-row" + (it.archived ? " archived" : "");
          var badge = (catalogKind === "fantasy" && realized.has(it.name)) ? '<span class="badge-realized">✓</span>' : "";
          var sub = [];
          if (it.brand) sub.push(esc(it.brand));
          if (it.partner) sub.push("👤 " + esc(it.partner));
          if (it.notes) sub.push(esc(it.notes));
          c.innerHTML =
            avatarHtml(it) +
            '<span class="partner-row-text">' +
              '<span class="partner-row-name">' + esc(it.name) + " " + badge + (it.archived ? ' <span class="muted">(архив)</span>' : "") + "</span>" +
              (sub.length ? '<span class="partner-row-notes">' + sub.join(" · ") + "</span>" : "") +
            "</span>";
          c.addEventListener("click", function () { catalogEditReturn = "catalog"; openCatalogEdit(it.id, it.kind); });
          list.appendChild(c);
        });
      });
    });
  }

  function updateCatalogEditKindUI() {
    var isToy = catalogEditKind === "toy";
    var isFantasy = catalogEditKind === "fantasy";
    $("ce-brand-wrap").classList.toggle("hidden", !isToy);
    $("ce-archive").classList.toggle("hidden", !isToy);
    if (isToy) $("ce-archive").textContent = catalogEditArchived ? "Вернуть из архива" : "В архив";
    $("ce-partner-wrap").classList.toggle("hidden", !isFantasy);
  }

  function populateCatalogPartnerSelect(selected) {
    DB.getAllPartners().then(function (partners) {
      var sel = $("ce-partner");
      if (!sel) return;
      sel.innerHTML = '<option value="">—</option>';
      partners.forEach(function (p) {
        var o = document.createElement("option");
        o.value = p.name;
        o.textContent = p.name;
        if (p.name === selected) o.selected = true;
        sel.appendChild(o);
      });
    });
  }

  function openCatalogEdit(id, kind) {
    editingCatalogId = id || null;
    catalogEditKind = kind || (id ? catalogEditKind : catalogKind);
    $("catalog-edit-title").textContent = KIND_META[catalogEditKind].single;
    $("ce-name").value = "";
    $("ce-notes").value = "";
    $("ce-brand").value = "";
    $("ce-photo").value = "";
    $("ce-photo-preview").innerHTML = "";
    catalogEditPhotoData = "";
    catalogEditBrand = "";
    catalogEditArchived = false;
    catalogEditPartner = "";
    updateCatalogEditKindUI();
    if (catalogEditKind === "fantasy") populateCatalogPartnerSelect("");
    $("btn-catalog-delete").classList.toggle("hidden", !id);
    if (id) {
      DB.getCatalogItem(id).then(function (it) {
        if (!it) { showView("catalog"); return; }
        catalogEditKind = it.kind || catalogEditKind;
        $("catalog-edit-title").textContent = KIND_META[catalogEditKind].single;
        $("ce-name").value = it.name || "";
        $("ce-notes").value = it.notes || "";
        $("ce-brand").value = it.brand || "";
        catalogEditPhotoData = it.photo || "";
        catalogEditBrand = it.brand || "";
        catalogEditArchived = !!it.archived;
        catalogEditPartner = it.partner || "";
        updateCatalogEditKindUI();
        if (catalogEditKind === "fantasy") populateCatalogPartnerSelect(catalogEditPartner);
        if (catalogEditPhotoData) {
          $("ce-photo-preview").innerHTML = '<img class="avatar avatar-lg" src="' + catalogEditPhotoData + '" alt="">';
        }
        showView("catalog-edit");
      });
    } else {
      showView("catalog-edit");
    }
  }

  function saveCatalogEdit() {
    var name = $("ce-name").value.trim();
    if (!name) { toast("Укажите название"); return; }
    var wasNew = !editingCatalogId;
    var nowIso = new Date().toISOString();
    var promise;
    if (editingCatalogId) {
      promise = DB.getCatalogItem(editingCatalogId).then(function (ex) {
        var it = ex || {};
        it.id = editingCatalogId;
        it.kind = it.kind || catalogEditKind;
        it.name = name;
        it.notes = $("ce-notes").value.trim();
        it.brand = catalogEditBrand;
        it.archived = !!catalogEditArchived;
        it.partner = catalogEditPartner;
        it.photo = catalogEditPhotoData;
        it.updatedAt = nowIso;
        return DB.putCatalogItem(it);
      });
    } else {
      promise = DB.putCatalogItem({
        kind: catalogEditKind, name: name,
        notes: $("ce-notes").value.trim(), brand: catalogEditBrand, archived: !!catalogEditArchived,
        partner: catalogEditPartner,
        photo: catalogEditPhotoData,
        createdAt: nowIso, updatedAt: nowIso
      });
    }
    promise.then(function () {
      toast("Сохранено");
      if (catalogEditReturn === "wizard") {
        if (wasNew) {
          var field = KIND_FIELD[catalogEditKind];
          if (field && draft && draft[field].indexOf(name) === -1) draft[field].push(name);
        }
        reopenWizard();
      } else {
        showView("catalog");
        renderCatalog();
      }
    }).catch(function (e) { toast("Ошибка сохранения: " + e.message); });
  }

  function deleteCatalogEdit() {
    if (!editingCatalogId) return;
    confirmDialog("Удалить?").then(function (ok) {
      if (!ok) return;
      DB.deleteCatalogItem(editingCatalogId).then(function () {
        toast("Удалено");
        if (catalogEditReturn === "wizard") { reopenWizard(); }
        else { showView("catalog"); renderCatalog(); }
      }).catch(function (e) { toast("Ошибка удаления: " + e.message); });
    });
  }

  // ---- просмотр записи + соматика ----
  function openDetail(id) {
    detailRecordId = id;
    detailMetric = "hr";
    detailWindow = 30;
    showView("detail");
    renderDetail();
  }

  function renderDetail() {
    DB.getRecord(detailRecordId).then(function (r) {
      if (!r) { showView("journal"); return; }
      var body = $("detail-body");
      var org = (r.orgasmsMe || 0) + (r.orgasmsPartner || 0);
      var meta = [];
      var pl = recordPartnerLabel(r);
      if (pl) meta.push(pl);
      if (r.place) meta.push("📍 " + esc(r.place));
      meta.push("⏱ " + (r.durationMin || 0) + " мин");

      var chips = [];
      (r.positions || []).forEach(function (p) { chips.push('<span class="chip-mini">' + esc(p) + "</span>"); });
      (r.costumes || []).forEach(function (x) { chips.push('<span class="chip-mini">🧥 ' + esc(x) + "</span>"); });
      (r.toys || []).forEach(function (x) { chips.push('<span class="chip-mini">🧸 ' + esc(x) + "</span>"); });
      (r.fantasies || []).forEach(function (x) { chips.push('<span class="chip-mini">✨ ' + esc(x) + "</span>"); });
      if ((r.contraceptives || []).length) {
        var contraTxt = "🍥 " + (r.contraceptives || []).join(", ");
        if ((r.contraceptiveCount || 0) > 1) contraTxt += " ×" + r.contraceptiveCount;
        chips.push('<span class="chip-mini">' + esc(contraTxt) + "</span>");
      }
      (r.tags || []).forEach(function (x) { chips.push('<span class="chip-mini tag">#' + esc(x) + "</span>"); });

      body.innerHTML =
        '<div class="detail-head">' +
          '<div class="detail-date">' +
            (r.garmin ? '<span class="garmin-badge">⌚</span>' : "") +
            esc(fmtDateTime(r.startedAt)) +
            (org ? ' <span class="record-org">💗 ' + org + "</span>" : "") +
          "</div>" +
          '<div class="record-meta">' + meta.join(" · ") + "</div>" +
          (chips.length ? '<div class="record-chips">' + chips.join("") + "</div>" : "") +
        "</div>";

      var somatic = document.createElement("div");
      somatic.className = "detail-somatic";
      body.appendChild(somatic);
      renderSomatic(somatic, r);
    });
  }

  function renderSomatic(el, r) {
    var startMs = new Date(r.startedAt).getTime();
    var rangeStartMs = startMs - detailWindow * 60000;
    var rangeEndMs = startMs + ((r.durationMin || 0) + detailWindow) * 60000;
    var rangeStart = minuteKeyFromDate(new Date(rangeStartMs));
    var rangeEnd = minuteKeyFromDate(new Date(rangeEndMs));
    var day = toDateKey(r.startedAt);

    // FE-013: соматика детали — из серверного somatic-series + daily-metrics (не локальных)
    var somaticFailed = false;
    Promise.all([
      Api.somatic.slice(rangeStart, rangeEnd).catch(function () { somaticFailed = true; return []; }),
      Api.daily.series(day, day).catch(function (e) { showReadError("Не удалось загрузить метрики дня: " + e.message); return []; })
    ]).then(function (res) {
      var points = (res[0] || []).map(function (p) { return { t: p.t, hr: p.hr, body_battery: p.bodyBattery }; });
      var d = (res[1] || [])[0] || {};
      var sl = d.sleepScore != null ? { score: d.sleepScore, durationMin: d.sleepDurationMin || 0 } : null;
      var wk = { stress: d.stress, hrv: d.hrv };
      points.sort(function (a, b) { return a.t < b.t ? -1 : (a.t > b.t ? 1 : 0); });

      var hrPts = points.filter(function (p) { return p.hr != null; }).map(function (p) { return p.hr; });
      var bbPts = points.filter(function (p) { return p.body_battery != null; })
        .sort(function (a, b) { return a.t < b.t ? -1 : 1; });
      var hrAvg = hrPts.length ? Math.round(hrPts.reduce(function (a, b) { return a + b; }, 0) / hrPts.length) : null;
      var hrMax = hrPts.length ? Math.max.apply(null, hrPts) : null;
      var bbFirst = bbPts.length ? bbPts[0].body_battery : null;
      var bbLast = bbPts.length ? bbPts[bbPts.length - 1].body_battery : null;
      var stress = (wk && wk.stress != null) ? wk.stress : null;
      var hrv = (wk && wk.hrv != null) ? wk.hrv : null;

      function row(label, value) {
        return '<div class="act-row"><span>' + label + "</span><b>" + value + "</b></div>";
      }
      var summary =
        '<div class="act-summary">' +
          row("Длительность", (r.durationMin || 0) + " мин") +
          row("Пульс (ср / макс)", hrAvg != null ? hrAvg + " / " + hrMax : "—") +
          row("Body Battery", (bbFirst != null && bbLast != null) ? bbFirst + " → " + bbLast + " (" + (bbLast - bbFirst) + ")" : "—") +
          row("Стресс за день", stress != null ? stress : "—") +
          row("Сон", (sl && sl.score != null) ? sl.score + " (" + ((sl.durationMin || 0) / 60).toFixed(1) + " ч)" : "—") +
          row("HRV (ночь)", hrv != null ? hrv : "—") +
        "</div>";

      el.innerHTML =
        "<h2>Соматика</h2>" + summary +
        '<div class="chips-grid" id="metric-chips"></div>' +
        '<div class="chips-grid" id="window-chips" style="margin-top:8px"></div>' +
        '<div class="chart-wrap"><canvas id="somatic-canvas"></canvas></div>' +
        '<div class="somatic-stats" id="somatic-stats"></div>';

      var mc = el.querySelector("#metric-chips");
      METRIC_ORDER.forEach(function (k) {
        var b = document.createElement("button");
        b.type = "button";
        b.className = "chip-toggle" + (detailMetric === k ? " on" : "");
        b.textContent = METRIC_META[k].label;
        b.addEventListener("click", function () { detailMetric = k; renderDetail(); });
        mc.appendChild(b);
      });

      var wc = el.querySelector("#window-chips");
      [15, 30, 60].forEach(function (w) {
        var b = document.createElement("button");
        b.type = "button";
        b.className = "chip-toggle" + (detailWindow === w ? " on" : "");
        b.textContent = "±" + w + " мин";
        b.addEventListener("click", function () { detailWindow = w; renderDetail(); });
        wc.appendChild(b);
      });

      var stats = drawChart($("somatic-canvas"), points, detailMetric, rangeStartMs, rangeEndMs, startMs);
      var s = $("somatic-stats");
      // FE-053: в прогоне 43842550626 ловилось `TypeError: Cannot set properties of null
      // (setting 'textContent') at app.js:1806` — элемента нет в DOM (вьюха перерисована).
      if (!s) return;
      if (stats.count) {
        var m = METRIC_META[detailMetric];
        s.textContent = "мин " + Math.round(stats.min) + " · ср " + Math.round(stats.avg) +
          " · макс " + Math.round(stats.max) + (m.unit ? " " + m.unit : "") + " · точек " + stats.count;
      } else {
        s.textContent = somaticFailed ? "Не удалось загрузить соматику" : "";
      }
    });
  }

  function drawChart(canvas, points, metricKey, startMs, endMs, markerMs) {
    // FE-048: canvas может быть null (вьюха перерисована / элемента нет в DOM) —
    // getContext и parentElement бросали TypeError в браузере пользователя.
    if (!canvas || !canvas.parentElement) return { min: null, avg: null, max: null, count: 0 };
    var ctx = canvas.getContext("2d");
    if (!ctx) return { min: null, avg: null, max: null, count: 0 };
    var dpr = window.devicePixelRatio || 1;
    var cssW = canvas.parentElement.clientWidth || 320;
    var cssH = 200;
    canvas.style.width = cssW + "px";
    canvas.style.height = cssH + "px";
    canvas.width = Math.round(cssW * dpr);
    canvas.height = Math.round(cssH * dpr);
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);

    var meta = METRIC_META[metricKey];
    var valid = points.filter(function (p) {
      var v = p[metricKey];
      return v !== null && v !== undefined && !isNaN(v);
    });
    ctx.clearRect(0, 0, cssW, cssH);

    if (valid.length < 2) {
      ctx.fillStyle = "#a49db4";
      ctx.font = "14px sans-serif";
      ctx.textAlign = "center";
      ctx.fillText("Нет данных в этом окне", cssW / 2, cssH / 2);
      return { min: null, avg: null, max: null, count: 0 };
    }

    var vals = valid.map(function (p) { return p[metricKey]; });
    var min = Math.min.apply(null, vals);
    var max = Math.max.apply(null, vals);
    if (max - min < 1) max = min + 1;
    var padY = (max - min) * 0.15;
    var yMin = Math.max(0, min - padY);
    var yMax = max + padY;
    var span = endMs - startMs || 1;

    function x(t) { return (t - startMs) / span * cssW; }
    function y(v) { return cssH - (v - yMin) / (yMax - yMin) * cssH; }

    ctx.strokeStyle = "#333040";
    ctx.fillStyle = "#a49db4";
    ctx.font = "11px sans-serif";
    ctx.lineWidth = 1;
    for (var g = 0; g <= 3; g++) {
      var gy = cssH * g / 3;
      var gv = yMax - (yMax - yMin) * g / 3;
      ctx.beginPath(); ctx.moveTo(0, gy); ctx.lineTo(cssW, gy); ctx.stroke();
      ctx.fillText(String(Math.round(gv)), 4, gy - 3);
    }

    ctx.beginPath();
    valid.forEach(function (p, i) {
      var px = x(new Date(p.t).getTime());
      var py = y(p[metricKey]);
      if (i === 0) ctx.moveTo(px, py); else ctx.lineTo(px, py);
    });
    ctx.strokeStyle = meta.color;
    ctx.lineWidth = 2;
    ctx.lineJoin = "round";
    ctx.stroke();

    ctx.lineTo(x(new Date(valid[valid.length - 1].t).getTime()), cssH);
    ctx.lineTo(x(new Date(valid[0].t).getTime()), cssH);
    ctx.closePath();
    ctx.fillStyle = meta.color + "22";
    ctx.fill();

    if (markerMs >= startMs && markerMs <= endMs) {
      var mx = x(markerMs);
      ctx.strokeStyle = "#f2eef7";
      ctx.setLineDash([4, 4]);
      ctx.beginPath(); ctx.moveTo(mx, 0); ctx.lineTo(mx, cssH); ctx.stroke();
      ctx.setLineDash([]);
    }

    var avg = vals.reduce(function (a, b) { return a + b; }, 0) / vals.length;
    return { min: min, avg: avg, max: max, count: vals.length };
  }

  // ---- импорт соматики/сна ----
  function parseSomaticCsv(text) {
    text = String(text || "").replace(/^\uFEFF/, "");
    var rows = CSV.parse(text);
    if (!rows.length) return [];
    var header = rows[0].map(function (h) { return String(h).trim().toLowerCase(); });
    var idx = {};
    header.forEach(function (h, i) { idx[h] = i; });
    function get(row) {
      for (var a = 1; a < arguments.length; a++) {
        var i = idx[arguments[a]];
        if (i !== undefined && row[i] !== undefined) return row[i];
      }
      return "";
    }
    function num(v) { if (v === "" || v == null) return null; var n = parseInt(v, 10); return isNaN(n) ? null : n; }
    var out = [];
    for (var r = 1; r < rows.length; r++) {
      var row = rows[r];
      var t = toMinuteKey(get(row, "timestamp", "time", "t", "datetime"));
      if (!t) continue;
      out.push({
        t: t,
        hr: num(get(row, "hr", "heart_rate")),
        stress: num(get(row, "stress")),
        body_battery: num(get(row, "body_battery", "bodybattery", "battery")),
        hrv: num(get(row, "hrv", "rmssd"))
      });
    }
    return out;
  }

  function parseSleepCsv(text) {
    text = String(text || "").replace(/^\uFEFF/, "");
    var rows = CSV.parse(text);
    if (!rows.length) return [];
    var header = rows[0].map(function (h) { return String(h).trim().toLowerCase(); });
    var idx = {};
    header.forEach(function (h, i) { idx[h] = i; });
    function get(row) {
      for (var a = 1; a < arguments.length; a++) {
        var i = idx[arguments[a]];
        if (i !== undefined && row[i] !== undefined) return row[i];
      }
      return "";
    }
    function num(v) { if (v === "" || v == null) return null; var n = parseInt(v, 10); return isNaN(n) ? null : n; }
    var out = [];
    for (var r = 1; r < rows.length; r++) {
      var row = rows[r];
      var d = toDateKey(get(row, "date", "day"));
      if (!d) continue;
      out.push({
        date: d,
        score: num(get(row, "sleep_score", "score")),
        durationMin: num(get(row, "duration_min", "duration")),
        deepMin: num(get(row, "deep_min", "deep")),
        lightMin: num(get(row, "light_min", "light")),
        remMin: num(get(row, "rem_min", "rem")),
        awakeMin: num(get(row, "awake_min", "awake"))
      });
    }
    return out;
  }

  function importSomaticFile(file) {
    file.text().then(function (text) {
      var pts = parseSomaticCsv(text);
      if (!pts.length) { toast("Нет данных в файле"); return; }
      DB.putSomaticBatch(pts).then(function () { toast("Соматика: " + pts.length + " точек"); });
    }).catch(function (e) { toast("Ошибка: " + e.message); });
  }

  function importSleepFile(file) {
    file.text().then(function (text) {
      var rows = parseSleepCsv(text);
      if (!rows.length) { toast("Нет данных в файле"); return; }
      DB.putSleepBatch(rows).then(function () { toast("Сон: " + rows.length + " записей"); });
    }).catch(function (e) { toast("Ошибка: " + e.message); });
  }

  // ---- импорт Garmin (диалог с автоопределением) ----
  function parseUSDate(s) {
    var parts = String(s || "").trim().split("/");
    if (parts.length !== 3) return null;
    var a = parseInt(parts[0], 10), b = parseInt(parts[1], 10), y = parseInt(parts[2], 10);
    var m, d;
    if (a > 12 && b <= 12) { m = b; d = a; } else { m = a; d = b; }
    if (!m || !d || isNaN(y)) return null;
    return y + "-" + pad(m) + "-" + pad(d);
  }

  function monthOf(label) {
    var s = String(label).toLowerCase().trim();
    for (var key in RU_MONTHS) { if (s.indexOf(key) === 0) return RU_MONTHS[key]; }
    return null;
  }
  function parsePart(part, defaultMonth) {
    var s = String(part).trim().toLowerCase();
    var m = null;
    for (var key in RU_MONTHS) {
      if (s.indexOf(key) === 0) { m = RU_MONTHS[key]; s = s.slice(key.length); break; }
    }
    var day = parseInt(s, 10);
    return { month: (m || defaultMonth), day: day };
  }
  function parseDurationRu(s) {
    var str = String(s || "").toLowerCase();
    var hm = /(\d+)\s*ч/.exec(str);
    var mm = /(\d+)\s*мин/.exec(str);
    var h = hm ? parseInt(hm[1], 10) : 0;
    var m = mm ? parseInt(mm[1], 10) : 0;
    return h * 60 + m;
  }

  function parseGarminTwoCol(text, field) {
    text = String(text || "").replace(/^\uFEFF/, "");
    var rows = CSV.parse(text);
    var out = [];
    for (var r = 1; r < rows.length; r++) {
      var row = rows[r];
      if (!row || row.length < 2) continue;
      var date = parseUSDate(row[0]);
      var val = parseInt(row[1], 10);
      if (!date || isNaN(val)) continue;
      var obj = { date: date };
      obj[field] = val;
      out.push(obj);
    }
    return out;
  }

  function parseSleepWeekly(text) {
    text = String(text || "").replace(/^\uFEFF/, "");
    var rows = CSV.parse(text);
    var out = [];
    var currentYear = new Date().getFullYear();
    for (var r = 1; r < rows.length; r++) {
      var row = rows[r];
      if (!row || row.length < 4) continue;
      var label = String(row[0]).trim();
      var norm = label.replace(/\s+-\s+/g, "|").replace(/-/g, "|");
      var parts = norm.split("|");
      if (parts.length < 2) continue;
      var first = parsePart(parts[0], null);
      var second = parsePart(parts[1], first.month);
      if (!first.month || isNaN(first.day) || isNaN(second.day)) continue;
      // у строк прошлого года Garmin добавляет колонку с годом: "Дек 25-31, 2025,76,..."
      var hasYear = /^\s*\d{4}\s*$/.test(String(row[1]));
      var year = hasYear ? parseInt(row[1], 10) : currentYear;
      var score = hasYear ? row[2] : row[1];
      var quality = hasYear ? row[3] : row[2];
      var durationStr = hasYear ? row[4] : row[3];
      currentYear = year;
      out.push({
        end: year + "-" + pad(second.month) + "-" + pad(second.day),
        start: year + "-" + pad(first.month) + "-" + pad(first.day),
        label: label,
        score: parseInt(score, 10) || null,
        quality: String(quality || ""),
        durationMin: parseDurationRu(durationStr)
      });
    }
    return out;
  }

  function detectImportType(rows) {
    if (!rows || !rows.length) return null;
    var header = rows[0].map(function (h) { return String(h).trim().toLowerCase(); });
    var joined = header.join(" ").toLowerCase();
    if (header.indexOf("timestamp") !== -1 || header.indexOf("time") !== -1 || header.indexOf("t") !== -1 || header.indexOf("datetime") !== -1) return "somatic_minute";
    if (header.indexOf("date") !== -1 && (joined.indexOf("sleep") !== -1 || header.indexOf("sleep_score") !== -1 || header.indexOf("duration_min") !== -1 || header.indexOf("deep_min") !== -1)) return "sleep_daily";
    if (header[0] === "дата" && (joined.indexOf("сред") !== -1 || joined.indexOf("качеств") !== -1 || joined.indexOf("рез") !== -1)) return "sleep_weekly";
    if (joined.indexOf("стресс") !== -1) return "stress_weekly";
    if (joined.indexOf("покой") !== -1 || joined.indexOf("пульса") !== -1) return "resting_weekly";
    return null;
  }

  function importWeekly(items, field) {
    return DB.getAllWeekly().then(function (existing) {
      var map = {};
      existing.forEach(function (e) { map[e.date] = e; });
      items.forEach(function (it) {
        var e = map[it.date] || { date: it.date };
        e[field] = it[field];
        map[it.date] = e;
      });
      var all = [];
      for (var k in map) all.push(map[k]);
      return DB.putWeeklyBatch(all);
    });
  }

  // FE-057: второй путь Garmin — серверный Connect/State/Sync; CSV остаётся запасным.
  function garminErrorCode(e) {
    var d = e && e.data, code = d && typeof d === "object" ? (d.code || "") : "";
    if (!code && typeof d === "string") {
      var m = d.match(/validation_error|not_connected|token_expired|upstream_unavailable/);
      if (m) code = m[0];
    }
    if (!code && e && e.message) {
      var m2 = String(e.message).match(/validation_error|not_connected|token_expired|upstream_unavailable/);
      if (m2) code = m2[0];
    }
    return code;
  }
  function garminErrorText(e) {
    var code = garminErrorCode(e);
    if (code === "validation_error") return "Проверьте токен Garmin и срок действия (ISO-8601 с часовым поясом).";
    if (code === "not_connected") return "Сначала подключите Garmin в Настройках.";
    if (code === "token_expired") return "Срок действия токена Garmin истёк. Вставьте новый токен.";
    if (code === "upstream_unavailable") return "Garmin или сеть временно недоступны. Повторите позже.";
    if (e && e.status === 401) return "Сессия истекла — войдите заново.";
    return apiErrorText(e, "Не удалось выполнить запрос Garmin");
  }
  function garminShowError(text) {
    var el = $("garmin-error");
    if (!el) return;
    el.textContent = text || "";
    el.classList.toggle("hidden", !text);
  }
  function renderGarminStatus() {
    var status = $("garmin-status"), sync = $("garmin-sync-status");
    if (!status) return Promise.resolve(null);
    if (!Api.config.token()) {
      status.textContent = "Состояние подключения: войдите, чтобы подключить Garmin";
      if (sync) sync.textContent = "";
      return Promise.resolve(null);
    }
    status.textContent = "Состояние подключения: проверяю…";
    return Api.garmin.state().then(function (s) {
      if (s && s.requiresReauth) {
        status.textContent = "Подключён, но срок действия токена истёк — вставьте новый токен";
      } else {
        status.textContent = "Подключён" + (s && s.tokenExpiry ? " · срок действия: " + s.tokenExpiry : "");
      }
      if (sync) {
        var metrics = s && s.metrics && s.metrics.length ? s.metrics.join(", ") : "не выбраны";
        var days = s && s.windowDays ? s.windowDays : 30;
        sync.textContent = "Метрики: " + metrics + " · окно: " + days + " дн. · последняя синхронизация: " + ((s && s.lastSync) || "ещё не было");
      }
      return s;
    }, function (e) {
      if (e && e.status === 404) {
        status.textContent = "Не подключён — вставьте токен Garmin, чтобы синхронизировать данные";
        if (sync) sync.textContent = "";
        return null;
      }
      status.textContent = garminErrorText(e);
      return null;
    });
  }
  function openGarminConnect(message) {
    $("garmin-token").value = "";
    $("garmin-token-expiry").value = "";
    $("garmin-modal-state").textContent = message || "Один токен Garmin: сервис сам обменяет его на короткоживущий токен. В браузере токен не сохраняется.";
    garminShowError(message && message.indexOf("истёк") !== -1 ? message : "");
    $("garmin-modal").classList.remove("hidden");
  }
  function connectGarmin() {
    var garminToken = $("garmin-token").value.trim();
    var tokenExpiry = $("garmin-token-expiry").value.trim();
    if (!garminToken) { garminShowError("Вставьте токен Garmin."); return; }
    if (tokenExpiry && (!Date.parse(tokenExpiry) || !/(?:Z|[+-]\d\d:?\d\d)$/i.test(tokenExpiry))) {
      garminShowError("Срок действия: ISO-8601 с часовым поясом, например 2027-01-31T00:00:00Z");
      return;
    }
    // Владелец 2026-11-23 + README §Garmin Personal API: у пользователя ОДИН «Personal API Key»
    // (GARMIN_API_KEY, префикс GCDC_); сервер обменивает его на короткоживущий OAuth2-токен (кэш 23 ч).
    // Поэтому в Connect пользователь передаёт только apiKey; oauthToken сервер получает сам.
    var credentials = { apiKey: garminToken };
    if (tokenExpiry) credentials.tokenExpiry = tokenExpiry;
    var btn = $("btn-garmin-connect");
    btn.disabled = true;
    garminShowError("");
    Api.garmin.connect(credentials).then(function (s) {
      $("garmin-token").value = "";
      $("garmin-token-expiry").value = "";
      $("garmin-modal").classList.add("hidden");
      btn.disabled = false;
      toast("Garmin подключён");
      renderGarminStatus();
      return s;
    }, function (e) {
      btn.disabled = false;
      garminShowError(garminErrorText(e));
    });
  }
  // FE-058 (07-activities-concontract §3–§5): синк — фоновое задание с прогрессом,
  // затем экран выбора занятий; 429 — локальный запрет повтора на retryAfterSec.
  var garminSyncBtnTimer = null;
  function garminLockSyncButtons(sec) {
    var until = Date.now() + (sec || 300) * 1000;
    if (garminSyncBtnTimer) clearTimeout(garminSyncBtnTimer);
    function tick() {
      var left = Math.max(0, Math.ceil((until - Date.now()) / 1000));
      var b = $("btn-journal-garmin");
      var s2 = $("btn-garmin-sync-now");
      if (left <= 0) {
        if (b) b.disabled = false;
        if (s2) s2.disabled = false;
        return;
      }
      if (b) { b.disabled = true; b.title = "Повтор через " + left + " с"; }
      if (s2) { s2.disabled = true; s2.title = "Повтор через " + left + " с"; }
      garminSyncBtnTimer = setTimeout(tick, 1000);
    }
    tick();
  }
  function garminSyncJobText(job) {
    if (!job) return "";
    var pct = job.totalDays ? Math.round((job.loadedDays || 0) * 100 / job.totalDays) : null;
    return "Синхронизация Garmin (" + (job.mode === "initial" ? "первая, за год" : "обновление") + ")" +
      (pct != null ? " · " + pct + "%" : "") + (job.status === "failed" ? " · ошибка" : "");
  }
  function pollGarminJob(depth) {
    return Api.garmin.state().then(function (s) {
      var job = s && s.job;
      if (!job) return s; // сервер ещё без задания (старый бэкенд) — не блокируем сценарий
      if (job.status === "done" || job.status === "failed") return s;
      if (depth > 600) return s; // ~10 мин потолок опроса (1 с интервал)
      return new Promise(function (r) { setTimeout(r, 1000); }).then(function () { return pollGarminJob(depth + 1); });
    });
  }
  function startGarminSync(origin) {
    if (!Api.config.token()) { toast("Войдите, чтобы синхронизировать Garmin"); return Promise.resolve(null); }
    return Api.garmin.state().then(function (s) {
      if (s && s.requiresReauth) {
        openGarminConnect("Срок действия токена Garmin истёк. Вставьте новый токен.");
        return null;
      }
      // §2: окно считает сервер — клиент шлёт только metrics (windowDays убран)
      var metrics = s && s.metrics && s.metrics.length ? s.metrics : ["hr", "steps"];
      return busyRun("Синхронизация Garmin", function () {
        return Api.garmin.sync(metrics).then(function (job) {
          // ответ 200 = SyncJob; ждём завершения опросом state.job (§3)
          if (job && (job.status === "queued" || job.status === "running")) {
            return pollGarminJob(0);
          }
          return Api.garmin.state();
        });
      }, function () { startGarminSync(origin); }).then(function (s2) {
        var job = s2 && s2.job;
        if (job && job.status === "failed") {
          toast("Синхронизация не удалась" + (job.error ? ": " + job.error : ""));
          renderGarminStatus();
          return null;
        }
        renderGarminStatus();
        if (origin === "journal") { showView("journal"); renderJournal(); }
        openGarminPick(); // §3: готово — экран выбора занятий
        return s2;
      });
    }, function (e) {
      if (e && e.status === 404) {
        openGarminConnect("Сначала подключите Garmin: вставьте токен Garmin.");
        return null;
      }
      if (e && e.status === 429) { // §5: серверный троттлинг — локальный запрет повтора
        var sec = (e.data && (e.data.retryAfterSec || e.data.retry_after_sec)) || 300;
        garminLockSyncButtons(sec);
        toast("Синхронизация слишком частая — повтор через " + sec + " с");
        return null;
      }
      if (garminErrorCode(e) === "token_expired") {
        openGarminConnect("Срок действия токена Garmin истёк. Вставьте новый токен.");
        return null;
      }
      toast(garminErrorText(e));
      return null;
    });
  }

  // FE-058 §3: экран выбора занятий (чекбоксы, imported ❤/🖤) → «Добавить» → start-from-garmin
  function garminPickRow(it) {
    // §4.6: startTimeLocal — локальное время как есть; секунды обрезаем до минут (формат журнала)
    var startedAt = String(it.start || it.startTimeLocal || "").replace(/(:\d\d)$/, "");
    var dur = Math.round((it.end && it.start ? (Date.parse(it.end) - Date.parse(it.start)) / 60000
      : (it.duration ? (it.duration < 60000 ? it.duration / 60 : it.duration / 1000) : 0)) || 0);
    return {
      activityId: String(it.activityId || it.id || ""),
      name: it.name || it.activityName || "Занятие",
      type: it.type || (it.activityType && it.activityType.typeKey) || "",
      startedAt: startedAt,
      durationMin: Math.round(dur),
      hrAvg: it.hrAvg != null ? it.hrAvg : (it.hr != null ? it.hr : null),
      imported: !!it.imported
    };
  }
  function openGarminPick() {
    var modal = $("garmin-pick-modal");
    if (!modal) { toast("Экран выбора занятий появится после обновления BE-178"); return; }
    $("garmin-pick-list").textContent = "Загружаем список занятий…";
    $("garmin-pick-add").disabled = true;
    $("garmin-pick-count").textContent = "";
    modal.classList.remove("hidden");
    Api.garmin.activities().then(function (d) {
      var items = (d && d.items) || d || [];
      var box = $("garmin-pick-list");
      box.textContent = "";
      if (!items.length) { box.textContent = "Новых занятий не найдено."; return; }
      items.forEach(function (it) {
        var r = garminPickRow(it);
        var row = document.createElement("label");
        row.className = "garmin-pick-row" + (r.imported ? " garmin-pick-imported" : "");
        var cb = document.createElement("input");
        cb.type = "checkbox";
        cb.value = r.activityId;
        cb.disabled = r.imported; // уже в журнале — не добавляем повторно (❤)
        cb.dataset.garmin = JSON.stringify(r);
        row.appendChild(cb);
        var txt = document.createElement("span");
        txt.textContent = (r.imported ? "❤ " : "🖤 ") + r.name +
          (r.type ? " · " + r.type : "") + " · " + (r.startedAt || "—") +
          (r.durationMin ? " · " + r.durationMin + " мин" : "") +
          (r.hrAvg != null ? " · пульс " + r.hrAvg : "");
        row.appendChild(txt);
        box.appendChild(row);
      });
      $("garmin-pick-add").disabled = false;
      $("garmin-pick-count").textContent = "Отметьте занятия для добавления";
      $("garmin-pick-add").addEventListener("click", addGarminPicked);
    }, function (e) {
      $("garmin-pick-list").textContent = "Не удалось загрузить занятия: " + garminErrorText(e);
    });
  }
  function addGarminPicked() {
    var checked = Array.prototype.slice.call(document.querySelectorAll("#garmin-pick-list input:checked"));
    if (!checked.length) { toast("Отметьте хотя бы одно занятие"); return; }
    var btn = $("garmin-pick-add");
    btn.disabled = true;
    // §4.5: добавление только для отмеченных; дубль-защита на сервере по garminId
    var chain = Promise.resolve();
    var firstId = null;
    checked.forEach(function (cb) {
      var r = JSON.parse(cb.dataset.garmin);
      chain = chain.then(function () {
        return Api.journal.startFromGarmin({ startedAt: r.startedAt, durationMin: r.durationMin, garminId: r.activityId })
          .then(function (res) { if (!firstId) firstId = (res && (res.id || res.aggregateId)) || null; return res; });
      });
    });
    chain.then(function () {
      $("garmin-pick-modal").classList.add("hidden");
      $("garmin-pick-add").removeEventListener("click", addGarminPicked);
      toast("Добавлено занятий: " + checked.length);
      renderJournal();
      if (firstId) openWizard(firstId); // GA-02: правка до завершения — визард первой записи
    }, function (e) {
      btn.disabled = false;
      toast("Не удалось добавить: " + apiErrorText(e, "ошибка"));
    });
  }

  // FE-057 (владелец 2026-11-23): CSV-путь удалён — экран импорта и его вызовы сняты;
  // разбор CSV остаётся недостижимым мёртвым кодом до отдельной чистки.

  // FE-030: результат импорта виден всегда — и успех, и ошибка
  function showImportMessage(text, isError) {
    var box = $("import-result");
    if (!box) return;
    $("import-type").textContent = text;
    $("import-preview").textContent = "";
    $("btn-import-apply").classList.toggle("hidden", !!isError);
    box.classList.remove("hidden");
  }
  function handleImportAnyFile(file) {
    file.text().then(function (text) {
      var rows = CSV.parse(String(text || "").replace(/^\uFEFF/, ""));
      var type = detectImportType(rows);
      if (!type) { showImportMessage("Формат не распознан — ожидается CSV Garmin", true); return; }
      var items, label;
      if (type === "stress_weekly") { items = parseGarminTwoCol(text, "stress"); label = "Недельный стресс"; }
      else if (type === "resting_weekly") { items = parseGarminTwoCol(text, "resting_hr"); label = "Пульс покоя (недели)"; }
      else if (type === "sleep_weekly") { items = parseSleepWeekly(text); label = "Сон (недели)"; }
      else if (type === "somatic_minute") { items = parseSomaticCsv(text); label = "Соматика (минуты)"; }
      else if (type === "sleep_daily") { items = parseSleepCsv(text); label = "Сон (дни)"; }
      if (!items || !items.length) { showImportMessage((label || "Файл") + ": нет данных", true); return; }
      pendingImport = { type: type, items: items };
      showImportMessage(label + " · " + items.length + " записей", false);
      $("import-preview").textContent = JSON.stringify(items.slice(0, 3));
    }).catch(function (e) {
      showImportMessage("Не удалось прочитать файл: " + e.message, true);
    });
  }

  function applyImport() {
    if (!pendingImport) return;
    var t = pendingImport.type, items = pendingImport.items;
    var p;
    if (t === "stress_weekly") p = importWeekly(items, "stress");
    else if (t === "resting_weekly") p = importWeekly(items, "resting_hr");
    else if (t === "sleep_weekly") p = DB.putSleepWeeklyBatch(items);
    else if (t === "somatic_minute") p = DB.putSomaticBatch(items);
    else if (t === "sleep_daily") p = DB.putSleepBatch(items);
    p.then(function () {
      pendingImport = null;
      showImportMessage("Импортировано: " + items.length, false);
      $("btn-import-apply").classList.add("hidden");
      toast("Импортировано: " + items.length);
    }).catch(function (e) {
      showImportMessage("Импорт не удался: " + e.message, true);
      toast("Ошибка: " + e.message);
    });
  }

  // ---- тренды ----
  function fmtDur(min) {
    if (min == null) return "";
    var m = min % 60, h = Math.floor(min / 60);
    return (h ? h + "ч " : "") + (m ? m + "мин" : (h ? "" : "0мин"));
  }

  function openTrends() { showView("trends"); renderTrends(); }

  // FE-040: индикатор для тяжёлых операций. Появляется только если операция длится > 300 мс
  // (быстрые ответы не «мигают»), на > 3 c переключается на «дольше обычного» + «Повторить».
  // Не блокирует интерфейс: баннер внизу, pointer-events только у кнопки.
  var busyState = null;
  function busyStart(label, retry) {
    if (busyState) busyStop();
    var el = document.createElement("div");
    el.className = "busy-banner";
    el.setAttribute("role", "status");
    el.setAttribute("aria-live", "polite");
    el.style.cssText = "position:fixed;left:12px;right:12px;bottom:12px;z-index:60;padding:10px 12px;" +
      "border-radius:12px;background:#1f2430;color:#fff;font:14px/1.3 system-ui,sans-serif;" +
      "box-shadow:0 6px 24px rgba(0,0,0,.35);display:none;pointer-events:none;";
    var text = document.createElement("span");
    text.textContent = label + "…";
    el.appendChild(text);
    var btn = document.createElement("button");
    btn.type = "button";
    btn.textContent = "Повторить";
    btn.style.cssText = "display:none;margin-left:10px;pointer-events:auto;border:0;border-radius:8px;" +
      "padding:6px 10px;background:#3b82f6;color:#fff;font:inherit;cursor:pointer;";
    el.appendChild(btn);
    document.body.appendChild(el);
    var showTimer = setTimeout(function () { el.style.display = "block"; }, 300);
    var slowTimer = setTimeout(function () {
      el.style.display = "block";
      text.textContent = label + ": дольше обычного";
      if (retry) {
        btn.style.display = "inline-block";
        btn.addEventListener("click", function () { busyStop(); retry(); });
      }
    }, 3000);
    busyState = { el: el, showTimer: showTimer, slowTimer: slowTimer };
    return busyState;
  }
  function busyStop() {
    if (!busyState) return;
    clearTimeout(busyState.showTimer);
    clearTimeout(busyState.slowTimer);
    if (busyState.el.parentNode) busyState.el.parentNode.removeChild(busyState.el);
    busyState = null;
  }
  function busyRun(label, task, retry) {
    busyStart(label, retry);
    return Promise.resolve().then(task).then(function (v) {
      busyStop();
      return v;
    }, function (e) {
      busyStop();
      throw e;
    });
  }

  function renderTrends() {
    var isCorr = trendTab === "corr";
    $("trend-trends").classList.toggle("hidden", isCorr);
    $("trend-corr").classList.toggle("hidden", !isCorr);
    $("trend-tabs").querySelectorAll("button").forEach(function (b) {
      b.classList.toggle("active", b.getAttribute("data-tab") === trendTab);
    });
    if (isCorr) { renderCorrelations(); return; }

    var cc = $("trend-chips");
    cc.innerHTML = "";
    ["stress", "resting_hr", "sleep", "hrv"].forEach(function (k) {
      var b = document.createElement("button");
      b.type = "button";
      b.className = "chip-toggle" + (trendMetric === k ? " on" : "");
      b.textContent = TREND_META[k].label;
      b.addEventListener("click", function () { trendMetric = k; renderTrends(); });
      cc.appendChild(b);
    });

    var canvas = $("trend-canvas");
    var list = $("trend-list");
    list.innerHTML = "";

    // FE-012: тренды — из серверного daily-metrics (локальный weekly наполнял только CSV-импорт)
    function dayKey(offset) {
      var d = new Date(); d.setDate(d.getDate() + offset);
      return d.getFullYear() + "-" + pad(d.getMonth() + 1) + "-" + pad(d.getDate());
    }
    var SERVER_FIELD = { stress: "stress", resting_hr: "restingHr", sleep: "sleepScore", hrv: "hrv" };
    var sf = SERVER_FIELD[trendMetric];

    busyRun("Считаем тренды", function () {
      return Api.daily.series(dayKey(-90), dayKey(0));
    }, renderTrends).then(function (items) {
      items = (items || []).slice().sort(function (a, b) { return (a.date || "") < (b.date || "") ? -1 : 1; });

      if (trendMetric === "sleep") {
        var withSleep = items.filter(function (s) { return s.sleepScore != null; });
        var pts = withSleep.map(function (s) { return { t: s.date, val: s.sleepScore }; });
        drawWeeklyChart(canvas, pts, TREND_META.sleep.color);
        $("trend-stats").textContent = withSleep.length ? "Дней: " + withSleep.length : "";
        withSleep.slice(-14).reverse().forEach(function (s) {
          var row = document.createElement("div");
          row.className = "sleep-card";
          row.innerHTML =
            '<div class="sleep-title">' + esc(s.date) + "</div>" +
            '<div class="sleep-line">Оценка: <b>' + s.sleepScore + "</b> · " + fmtDur(s.sleepDurationMin || 0) + "</div>";
          list.appendChild(row);
        });
      } else {
        var pts2 = items.filter(function (w) { return w[sf] != null; }).map(function (w) { return { t: w.date, val: w[sf] }; });
        drawWeeklyChart(canvas, pts2, TREND_META[trendMetric].color);
        $("trend-stats").textContent = pts2.length ? "Дней: " + pts2.length : "";
      }
    }).catch(function () {
      drawWeeklyChart(canvas, [], TREND_META[trendMetric].color);
      $("trend-stats").textContent = "";
    });
  }

  function drawWeeklyChart(canvas, pts, color) {
    var ctx = canvas.getContext("2d");
    var dpr = window.devicePixelRatio || 1;
    var cssW = canvas.parentElement.clientWidth || 320;
    var cssH = 200;
    canvas.style.width = cssW + "px";
    canvas.style.height = cssH + "px";
    canvas.width = Math.round(cssW * dpr);
    canvas.height = Math.round(cssH * dpr);
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.clearRect(0, 0, cssW, cssH);

    if (pts.length < 2) {
      ctx.fillStyle = "#a49db4";
      ctx.font = "14px sans-serif";
      ctx.textAlign = "center";
      ctx.fillText("Нет данных", cssW / 2, cssH / 2);
      return;
    }

    var vals = pts.map(function (p) { return p.val; });
    var min = Math.min.apply(null, vals), max = Math.max.apply(null, vals);
    if (max - min < 1) max = min + 1;
    var yMin = Math.max(0, min - (max - min) * 0.15), yMax = max + (max - min) * 0.15;
    function x(i) { return pts.length === 1 ? cssW / 2 : i / (pts.length - 1) * cssW; }
    function y(v) { return cssH - (v - yMin) / (yMax - yMin) * cssH; }

    ctx.strokeStyle = "#333040"; ctx.fillStyle = "#a49db4"; ctx.font = "11px sans-serif"; ctx.lineWidth = 1;
    for (var g = 0; g <= 3; g++) {
      var gy = cssH * g / 3;
      var gv = yMax - (yMax - yMin) * g / 3;
      ctx.beginPath(); ctx.moveTo(0, gy); ctx.lineTo(cssW, gy); ctx.stroke();
      ctx.fillText(String(Math.round(gv)), 4, gy - 3);
    }

    ctx.beginPath();
    pts.forEach(function (p, i) {
      var px = x(i), py = y(p.val);
      if (i === 0) ctx.moveTo(px, py); else ctx.lineTo(px, py);
    });
    ctx.strokeStyle = color; ctx.lineWidth = 2; ctx.lineJoin = "round"; ctx.stroke();
    ctx.lineTo(x(pts.length - 1), cssH); ctx.lineTo(x(0), cssH); ctx.closePath();
    ctx.fillStyle = color + "22"; ctx.fill();

    ctx.fillStyle = "#a49db4";
    ctx.textAlign = "left"; ctx.fillText(pts[0].t.slice(2), 4, cssH - 4);
    ctx.textAlign = "center"; ctx.fillText(pts[Math.floor(pts.length / 2)].t.slice(2), cssW / 2, cssH - 4);
    ctx.textAlign = "right"; ctx.fillText(pts[pts.length - 1].t.slice(2), cssW - 4, cssH - 4);
  }
  // ---- корреляции ----
  // FE-017: Pearson считает сервер (MV analytics_correlations); клиент только рендерит
  function renderCorrelations() {
    function dayKey(offset) {
      var d = new Date(); d.setDate(d.getDate() + offset);
      return d.getFullYear() + "-" + pad(d.getMonth() + 1) + "-" + pad(d.getDate());
    }
    // FE-012: корреляции — из серверных daily-metrics + somatic-series (не локальных weekly/sleep)
    Promise.all([DB.getAllRecords(), Api.daily.series(dayKey(-90), dayKey(0)).catch(function (e) { showReadError("Не удалось загрузить метрики за 90 дней: " + e.message); return []; })]).then(function (res) {
      var records = res[0].slice().sort(function (a, b) { return (a.startedAt || "") < (b.startedAt || "") ? -1 : 1; });
      var daily = {};
      (res[1] || []).forEach(function (d) { daily[d.date] = d; });
      var summary = $("corr-summary");
      var table = $("corr-table");
      if (records.length < 3) {
        summary.textContent = "Нужно хотя бы 3 записи.";
        table.innerHTML = "";
        return;
      }
      var tasks = records.map(function (r) {
        var startMs = new Date(r.startedAt).getTime();
        var rs = minuteKeyFromDate(new Date(startMs - 10 * 60000));
        var re = minuteKeyFromDate(new Date(startMs + ((r.durationMin || 0) + 10) * 60000));
        return Api.somatic.slice(rs, re).catch(function (e) { showReadError("Не удалось загрузить соматику за период: " + e.message); return []; }).then(function (points) {
          points = points || [];
          var hr = points.filter(function (p) { return p.hr != null; }).map(function (p) { return p.hr; });
          var bb = points.filter(function (p) { return p.bodyBattery != null; })
            .sort(function (a, b) { return a.t < b.t ? -1 : 1; });
          var day = String(r.startedAt || "").slice(0, 10);
          var d = daily[day] || {};
          return {
            r: r,
            avgHr: hr.length ? hr.reduce(function (a, b) { return a + b; }, 0) / hr.length : null,
            maxHr: hr.length ? Math.max.apply(null, hr) : null,
            bbDrop: bb.length >= 2 ? bb[bb.length - 1].bodyBattery - bb[0].bodyBattery : null,
            stress: d.stress != null ? d.stress : null,
            sleepScore: d.sleepScore != null ? d.sleepScore : null
          };
        });
      });
      Promise.all(tasks).then(function (rows) {
        var html = '<table class="corr-table"><thead><tr><th>Дата</th><th>Мин</th><th>Орг</th><th>Пульс</th><th>Макс</th><th>BB Δ</th><th>Сон</th><th>Стресс</th></tr></thead><tbody>';
        rows.forEach(function (x) {
          var org = (x.r.orgasmsMe || 0) + (x.r.orgasmsPartner || 0);
          html += "<tr><td>" + esc(String(x.r.startedAt || "").slice(0, 10)) + "</td>" +
            "<td>" + (x.r.durationMin || 0) + "</td>" +
            "<td>" + org + "</td>" +
            "<td>" + (x.avgHr != null ? Math.round(x.avgHr) : "—") + "</td>" +
            "<td>" + (x.maxHr != null ? x.maxHr : "—") + "</td>" +
            "<td>" + (x.bbDrop != null ? x.bbDrop : "—") + "</td>" +
            "<td>" + (x.sleepScore != null ? x.sleepScore : "—") + "</td>" +
            "<td>" + (x.stress != null ? x.stress : "—") + "</td></tr>";
        });
        html += "</tbody></table>";
        table.innerHTML = html;

        // FE-017: коэффициенты — из серверного MV, клиент не считает Pearson
        Api.analytics.correlations().then(function (list) {
          var arr = (list || []).filter(function (c) {
            return c && c.n >= 3 && c.coefficient != null && isFinite(c.coefficient);
          });
          if (!arr.length) {
            summary.textContent = "Недостаточно данных для коэффициентов.";
            return;
          }
          summary.innerHTML = arr.map(function (c) {
            return '<div class="corr-coef"><span>' + esc(c.label) + "</span><b>" + Number(c.coefficient).toFixed(2) +
              '</b><span class="muted">n=' + c.n + "</span>" +
              (c.explanation ? '<div class="muted small">' + esc(c.explanation) + "</div>" : "") + "</div>";
          }).join("");
        }, function (e) {
          summary.textContent = "Корреляции недоступны: " + e.message;
        });
      });
    });
  }

  // ---- CSV ----
  function recordsToCsv(records) {
    var rows = [CSV_HEADERS];
    records.forEach(function (r) {
      rows.push([
        r.id || "", r.startedAt || "", r.durationMin || 0, r.partner || "", r.place || "",
        (r.positions || []).join(";"), (r.tags || []).join(";"),
        (r.costumes || []).join(";"), (r.toys || []).join(";"), (r.fantasies || []).join(";"),
        r.orgasmsMe || 0, r.orgasmsPartner || 0,
        (r.orgasmMeType || []).join(";"), r.orgasmMeRating || 0,
        (r.orgasmPartnerType || []).join(";"), r.orgasmPartnerRating || 0,
        (r.contraceptives || []).join(";"), r.contraceptiveCount || 0,
        r.garmin ? 1 : 0
      ]);
    });
    return CSV.stringify(rows);
  }

  function csvToRecords(text) {
    text = String(text || "").replace(/^\uFEFF/, "");
    var rows = CSV.parse(text);
    if (!rows.length) return [];
    var header = rows[0].map(function (h) { return String(h).trim().toLowerCase(); });
    var idx = {};
    header.forEach(function (h, i) { idx[h] = i; });
    function get(row) {
      for (var a = 1; a < arguments.length; a++) {
        var i = idx[arguments[a]];
        if (i !== undefined && row[i] !== undefined) return row[i];
      }
      return "";
    }
    function splitList(s) {
      if (!s) return [];
      return String(s).split(";").map(function (x) { return x.trim(); }).filter(Boolean);
    }
    var out = [];
    for (var r = 1; r < rows.length; r++) {
      var row = rows[r];
      var id = String(get(row, "id") || "").trim();
      out.push({
        id: id || uuid(),
        startedAt: String(get(row, "started_at", "startedat") || ""),
        durationMin: parseInt(get(row, "duration_min", "durationmin") || "0", 10) || 0,
        partner: String(get(row, "partner") || ""),
        place: String(get(row, "place") || ""),
        positions: splitList(get(row, "positions")),
        tags: splitList(get(row, "tags")),
        costumes: splitList(get(row, "costumes")),
        toys: splitList(get(row, "toys")),
        fantasies: splitList(get(row, "fantasies")),
        orgasmsMe: parseInt(get(row, "orgasms_me", "orgasmsme") || "0", 10) || 0,
        orgasmsPartner: parseInt(get(row, "orgasms_partner", "orgasmspartner") || "0", 10) || 0,
        orgasmMeType: splitList(get(row, "orgasm_me_type")),
        orgasmMeRating: parseInt(get(row, "orgasm_me_rating") || "0", 10) || 0,
        orgasmPartnerType: splitList(get(row, "orgasm_partner_type")),
        orgasmPartnerRating: parseInt(get(row, "orgasm_partner_rating") || "0", 10) || 0,
        contraceptives: splitList(get(row, "contraceptives")),
        contraceptiveCount: parseInt(get(row, "contraceptive_count") || "0", 10) || 0,
        garmin: String(get(row, "garmin")) === "1",
        createdAt: new Date().toISOString(),
        updatedAt: new Date().toISOString()
      });
    }
    return out;
  }

  function downloadCsv() {
    busyRun("Готовим CSV", function () { return DB.getAllRecords(); }, downloadCsv).then(function (records) {
      var csv = "\uFEFF" + recordsToCsv(records);
      var blob = new Blob([csv], { type: "text/csv;charset=utf-8" });
      var url = URL.createObjectURL(blob);
      var a = document.createElement("a");
      a.href = url;
      a.download = "xdiary-" + new Date().toISOString().slice(0, 10) + ".csv";
      document.body.appendChild(a);
      a.click();
      a.remove();
      setTimeout(function () { URL.revokeObjectURL(url); }, 1000);
      toast("Экспортировано в CSV");
    }).catch(function (e) {
      // FE-040: раньше ошибка выгрузки терялась молча — спиннер висел бы бесконечно
      toast("Не удалось выгрузить: " + (e && e.message ? e.message : "ошибка"));
    });
  }

  function importCsvFile(file) {
    file.text().then(function (text) {
      var records = csvToRecords(text);
      if (!records.length) { toast("CSV пуст или не распознан"); return; }
      var chain = Promise.resolve();
      records.forEach(function (rec) { chain = chain.then(function () { return DB.putRecord(rec); }); });
      chain.then(function () {
        toast("Импортировано записей: " + records.length);
        renderJournal();
      });
    }).catch(function (e) { toast("Ошибка импорта: " + e.message); });
  }

  // ---- Миграция IndexedDB → бэкенд (FE-003) ----
  var migrating = false;
  function forEachSeq(list, fn) {
    return list.reduce(function (p, item) { return p.then(function () { return fn(item); }); }, Promise.resolve());
  }
  function migrateData() {
    if (migrating) { toast("Миграция уже выполняется"); return; }
    if (!window.confirm("Перенести локальные данные (журнал/партнёры/каталог) в бэкенд? Повторный запуск пропустит дубли.")) return;
    migrating = true;
    toast("Миграция начата…");
    var nameToId = {};
    var n = { partners: 0, catalog: 0, records: 0, skipped: 0 };

    DB.rawPartners()
      .then(function (ps) {
        return forEachSeq(ps || [], function (p) {
          return DB.putPartner({ name: p.name, photo: p.photo || "", gender: p.gender || "female", notes: p.notes || "" })
            .then(function (saved) { nameToId[p.name] = saved.id; n.partners++; })
            .catch(function () {});
        });
      })
      .then(function () {
        return DB.rawCatalog().then(function (cs) {
          return forEachSeq(cs || [], function (it) {
            return DB.putCatalogItem({ kind: it.kind, name: it.name, photo: it.photo || "", notes: it.notes || "", brand: it.brand || "", archived: !!it.archived, partner: it.partner || "" })
              .then(function () { n.catalog++; })
              .catch(function () {});
          });
        });
      })
      .then(function () {
        return Promise.all([DB.rawRecords(), DB.getAllRecords()]).then(function (res) {
          var seen = {};
          (res[1] || []).forEach(function (r) { seen[(r.startedAt || "") + "|" + (r.partnerId || "") + "|" + (r.durationMin || 0)] = true; });
          return forEachSeq(res[0] || [], function (r) {
            var pid = nameToId[r.partner] || "";
            var key = (r.startedAt || "") + "|" + pid + "|" + (r.durationMin || 0);
            if (seen[key]) { n.skipped++; return Promise.resolve(); }
            seen[key] = true;
            r.partnerId = pid;
            return DB.putRecord(r).then(function () { n.records++; }).catch(function () {});
          });
        });
      })
      .then(function () {
        migrating = false;
        toast("Миграция: партнёров " + n.partners + ", каталога " + n.catalog + ", записей " + n.records + " (пропущено " + n.skipped + ")");
        renderJournal(); renderPartners(); renderCatalog();
      })
      .catch(function (e) {
        migrating = false;
        toast("Ошибка миграции: " + e.message);
      });
  }

  // ---- PIN (диалог) ----
  function refreshPinStatus() {
    Pin.hasPin().then(function (has) {
      $("pin-status").textContent = has ? "PIN-код установлен" : "PIN-код не установлен";
      $("btn-pin-open").textContent = has ? "Сменить PIN" : "Установить PIN";
    });
  }
  function openPinDialog() {
    Pin.hasPin().then(function (has) {
      $("pin-current-wrap").classList.toggle("hidden", !has);
      $("btn-pin-remove").classList.toggle("hidden", !has);
      $("pin-current").value = "";
      $("pin-new").value = "";
      $("pin-confirm").value = "";
      $("pin-modal").classList.remove("hidden");
      $("pin-new").focus();
    });
  }
  function applyPin() {
    Pin.hasPin().then(function (has) {
      var cur = $("pin-current").value;
      var nw = $("pin-new").value;
      var cf = $("pin-confirm").value;
      var proceed = Promise.resolve(true);
      if (has) {
        proceed = Pin.verifyPin(cur).then(function (ok) {
          if (!ok) { toast("Текущий PIN неверен"); return false; }
          return true;
        });
      }
      proceed.then(function (ok) {
        if (!ok) return;
        if (!Pin.isValidPin(nw)) { toast("Новый PIN: 4–8 цифр"); return; }
        if (nw !== cf) { toast("PIN не совпадают"); return; }
        Pin.setPin(nw).then(function () {
          // FE-042 / ADR-021: PIN только локальный, серверная синхронизация снята (этап 1).
          toast("PIN сохранён");
          $("pin-modal").classList.add("hidden");
          refreshPinStatus();
        });
      });
    });
  }
  function removePinNow() {
    var cur = $("pin-current").value;
    if (!cur) { toast("Введите текущий PIN"); return; }
    confirmDialog("Удалить PIN-код?").then(function (ok) {
      if (!ok) return;
      // FE-042 / ADR-021: PIN локальный — проверяем его локально (раньше проверял сервер),
      // затем снимаем только локально; серверные /privacy/pin/* фронт не вызывает с 0.90.
      Pin.verifyPin(cur).then(function (valid) {
        if (!valid) { toast("Текущий PIN неверен"); return; }
        Pin.removePin().then(function () {
          toast("PIN удалён");
          Api.auth.logout();
          $("pin-modal").classList.add("hidden");
          refreshPinStatus();
        });
      });
    });
  }

  // ---- полная очистка ----
  function wipeAll() {
    confirmDialog("Стереть все данные (записи, соматику, сон, тренды) и PIN-код? Это необратимо.").then(function (ok) {
      if (!ok) return;
      Promise.all([DB.clearRecords(), DB.clearSomatic(), DB.clearSleep(), DB.clearWeekly(), DB.clearSleepWeekly(), Pin.removePin()]).then(function () {
        Api.auth.logout();
        toast("Все данные удалены");
        renderJournal();
        refreshPinStatus();
      });
    });
  }

  // ---- инициализация ----
  function init() {
    // FE-036: первый экран — заставка, а не замок; замок показываем только если PIN реально есть
    showView("splash");
    if ("serviceWorker" in navigator) {
      navigator.serviceWorker.register("./sw.js").catch(function () {});
    }
    if ($("app-version")) $("app-version").textContent = "XDiary v" + APP_VERSION + " · если видите старое поведение — обновите страницу";
    if ($("app-version-inline")) $("app-version-inline").textContent = "v" + APP_VERSION;

    $("pin-submit").addEventListener("click", unlock);
    // FE-032: явный выход с экрана блокировки — сброс локального PIN и онбординг
    $("btn-pin-forgot").addEventListener("click", function () {
      console.log("lock: «Забыли PIN» -> сброс локального PIN, онбординг");
      withTimeout(Pin.removePin(), 3000, null).then(function () { openOnboarding(); }, function (e) { console.error("forgotPin:", e); openOnboarding(); });
    });
    $("pin-input").addEventListener("keydown", function (e) { if (e.key === "Enter") unlock(); });

    $("btn-new").addEventListener("click", function () { openWizard(null); });
  // FE-057: «Из Garmin» — серверный sync; CSV остаётся отдельной кнопкой в Настройках.
  if ($("btn-journal-garmin")) {
    $("btn-journal-garmin").addEventListener("click", function () { startGarminSync("journal"); });
  }

    $("tab-journal").addEventListener("click", function () { showView("journal"); });
    $("tab-partners").addEventListener("click", function () { renderPartners(); showView("partners"); });
    $("tab-catalog").addEventListener("click", function () { renderCatalog(); showView("catalog"); });
    $("tab-trends").addEventListener("click", function () { openTrends(); });
    $("tab-settings").addEventListener("click", function () { refreshPinStatus(); renderIdentStatus(); renderGarminStatus(); showView("settings"); });

    $("btn-partner-add").addEventListener("click", function () { partnerEditReturn = "partners"; openPartnerEdit(null); });
    $("btn-partner-edit-back").addEventListener("click", function () {
      if (partnerEditReturn === "wizard") { reopenWizard(); }
      else { showView("partners"); renderPartners(); }
    });
    $("btn-partner-save").addEventListener("click", savePartnerEdit);
    $("btn-partner-delete").addEventListener("click", deletePartnerEdit);
    $("pe-photo").addEventListener("change", function (e) {
      var f = e.target.files && e.target.files[0];
      if (!f) return;
      fileToResizedDataUrl(f, 512).then(function (dataUrl) {
        partnerEditPhotoData = dataUrl;
        $("pe-photo-preview").innerHTML = '<img class="avatar avatar-lg" src="' + dataUrl + '" alt="">';
      }).catch(function () { toast("Не удалось загрузить фото"); });
    });

    // каталог
    $("btn-catalog-add").addEventListener("click", function () { catalogEditReturn = "catalog"; openCatalogEdit(null, catalogKind); });
    $("catalog-tabs").querySelectorAll("button").forEach(function (b) {
      b.addEventListener("click", function () {
        catalogKind = b.getAttribute("data-kind");
        $("catalog-tabs").querySelectorAll("button").forEach(function (x) { x.classList.toggle("active", x === b); });
        renderCatalog();
      });
    });
    $("btn-catalog-edit-back").addEventListener("click", function () {
      if (catalogEditReturn === "wizard") { reopenWizard(); }
      else { showView("catalog"); renderCatalog(); }
    });
    $("btn-catalog-save").addEventListener("click", saveCatalogEdit);
    $("btn-catalog-delete").addEventListener("click", deleteCatalogEdit);
    $("ce-photo").addEventListener("change", function (e) {
      var f = e.target.files && e.target.files[0];
      if (!f) return;
      fileToResizedDataUrl(f, 512).then(function (dataUrl) {
        catalogEditPhotoData = dataUrl;
        $("ce-photo-preview").innerHTML = '<img class="avatar avatar-lg" src="' + dataUrl + '" alt="">';
      }).catch(function () { toast("Не удалось загрузить фото"); });
    });
    $("ce-brand").addEventListener("input", function (e) { catalogEditBrand = e.target.value.trim(); });
    $("ce-partner").addEventListener("change", function (e) { catalogEditPartner = e.target.value; });
    $("ce-archive").addEventListener("click", function () {
      catalogEditArchived = !catalogEditArchived;
      $("ce-archive").textContent = catalogEditArchived ? "Вернуть из архива" : "В архив";
    });

    $("btn-detail-back").addEventListener("click", function () { showView("journal"); });
    // FE-018 ч.2: телефон → SMS OTP → link-partner + «это я» в настройках
    $("btn-onb-phone").addEventListener("click", submitOnbPhone);
    $("btn-onb-otp").addEventListener("click", submitOnbOtp);
    // FE-038 (0.88): шаг «Кто вы?»
    if ($("btn-onb-profile")) $("btn-onb-profile").addEventListener("click", submitOnbProfile);
    if ($("onb-gender-male")) $("onb-gender-male").addEventListener("click", function () { selectOnbGender("male"); });
    if ($("onb-gender-female")) $("onb-gender-female").addEventListener("click", function () { selectOnbGender("female"); });
    if ($("onb-name")) $("onb-name").addEventListener("input", onbProfileReady);
    // P0: перезапрос кода из шага OTP (по тому же номеру)
    // FE-047 (0.102): BE-092 выкачен на dev — «номер уже зарегистрирован» отдаёт 409
    // со структурированным телом {error, clientId, delivery}, код переотправляется,
    // лимит отвечает 429. Значит повторный POST /clients И ЕСТЬ переотправка кода:
    // disabled снят, кнопка снова вызывает submitOnbPhone().
    $("btn-onb-resend").addEventListener("click", submitOnbPhone);
    $("onb-phone-input").addEventListener("keydown", function (e) { if (e.key === "Enter") submitOnbPhone(); });
    $("onb-otp-input").addEventListener("keydown", function (e) { if (e.key === "Enter") submitOnbOtp(); });
    // FE-023: вход в идентификацию из Настроек + сброс устройства (данные на сервере не трогаем)
    $("btn-ident-start").addEventListener("click", function () { openOnboarding(); });
    $("btn-ident-logout").addEventListener("click", function () {
      confirmDialog("Сбросить устройство? Локальный PIN, вход и кэш будут удалены; записи на сервере сохранятся.").then(function (ok) {
        if (!ok) return;
        try {
          localStorage.removeItem("xdiary.clientId");
          localStorage.removeItem("xdiary.legacy");
        } catch (e) {}
        Api.config.setToken("");
        Api.config.setRefresh("");
        // FE-023: сбросить SW-кэш, иначе после сброса отдаётся старая сборка
        if (window.caches && caches.keys) {
          caches.keys().then(function (keys) {
            keys.forEach(function (k) { caches.delete(k); });
          }).catch(function () {});
        }
        // FE-023: локальный PIN хранится в IndexedDB — без removePin() hasPin останется true и покажется PIN-экран
        Pin.removePin().then(done, done);
        function done() { toast("Устройство сброшено"); openOnboarding(); }
      });
    });
    $("btn-detail-edit").addEventListener("click", function () { if (detailRecordId) openWizard(detailRecordId); });
    $("btn-garmin-open").addEventListener("click", function () { openGarminConnect(); });
    $("btn-garmin-sync-now").addEventListener("click", function () { startGarminSync("settings"); });
    $("btn-garmin-connect").addEventListener("click", connectGarmin);
    $("garmin-cancel").addEventListener("click", function () { $("garmin-modal").classList.add("hidden"); garminShowError(""); });
    $("garmin-pick-cancel").addEventListener("click", function () {
      $("garmin-pick-modal").classList.add("hidden");
      $("garmin-pick-add").removeEventListener("click", addGarminPicked);
    });

    $("btn-wizard-close").addEventListener("click", function () { showView("journal"); });

    $("btn-pin-open").addEventListener("click", openPinDialog);
    $("btn-pin-set").addEventListener("click", applyPin);
    $("btn-pin-remove").addEventListener("click", removePinNow);
    $("pin-cancel").addEventListener("click", function () { $("pin-modal").classList.add("hidden"); });
    $("my-gender-male").addEventListener("click", function () { setMyGender("male"); });
    $("my-gender-female").addEventListener("click", function () { setMyGender("female"); });
    $("pe-gender-male").addEventListener("click", function () { partnerEditGender = "male"; renderPartnerGender(); });
    $("pe-gender-female").addEventListener("click", function () { partnerEditGender = "female"; renderPartnerGender(); });
    DB.getMeta("myGender").then(function (r) { myGender = (r && r.value) || "male"; renderMyGender(); });
    if ($("btn-migrate")) $("btn-migrate").addEventListener("click", migrateData);
    $("btn-wipe").addEventListener("click", wipeAll);

    $("trend-tabs").querySelectorAll("button").forEach(function (b) {
      b.addEventListener("click", function () { trendTab = b.getAttribute("data-tab"); renderTrends(); });
    });
    if ($("api-server")) $("api-server").textContent = "Сервер: " + Api.config.base().replace(/^https?:\/\//, "");
    // автоблокировка после долгого скрытия приложения
    var hiddenAt = 0;
    document.addEventListener("visibilitychange", function () {
      if (document.hidden) hiddenAt = Date.now();
      else if (hiddenAt && Date.now() - hiddenAt > 2 * 60 * 1000) lock();
    });

    // FE: сначала токен (lock), потом рендер журнала — иначе /partners уходит без Authorization → 401
    lock();
    // FE-022/FE-029: страховка — если через 2с ни один экран не виден или висит замок без PIN
    // FE-046 критерий 3 (спека startup-api-error, TE-104): страховка стояла ровно на 2000 мс,
    // а спека требует, чтобы заставка ушла ЗА 2000 мс при API=500 — это была гонка.
    // 1400 мс даёт запас: ensureView прячет splash сразу, как только не видно другого экрана.
    setTimeout(function () { if (!bootSettled) ensureView(); }, 1400);
    // startup-api-error (#25): если и после этого ни один экран не виден (API=500 на старте,
    // разметка не догрузилась), показываем экран и ВИДИМУЮ ошибку, а не пустоту.
    setTimeout(function () {
      if (bootSettled) return; // экран уже показан — сторож не вмешивается
      try { ensureView(); } catch (e) { console.error("watchdog/ensureView:", e); }
      var any = false;
      for (var i = 0; i < VIEWS.length; i++) {
        if (VIEWS[i] === "splash") continue;
        var el = $("view-" + VIEWS[i]);
        if (el && !el.classList.contains("hidden")) { any = true; break; }
      }
      if (!any) forceVisibleScreen("watchdog 2600ms: ни одного экрана");
    }, 2600);
    window.addEventListener("pageshow", function (e) { if (e.persisted) ensureView(); });
  }

  document.addEventListener("DOMContentLoaded", function () {
    // FE-029: если init() упал на раннем шаге, экран всё равно должен появиться
    try { init(); } catch (e) { console.error("init failed:", e); ensureView(); }
  });
})();
