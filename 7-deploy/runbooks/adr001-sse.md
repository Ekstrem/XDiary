# Ранбук: ADR-001 SSE — доставка и эксплуатация (DO-160/DO-161)

> Скелет (подготовительная часть). Основная реализация — после BE-172 (SSE endpoint).
> Статус: черновик @DO. Источник: ADR-001, контракт 03-ddd/BC-Messages/07-notification-api.md.

## Цепочка доставки SSE (текущая и TOBE)

### AS-IS (переходный период, туннель)
```
DSH-плагин → http://127.0.0.1:18090 (SSH-туннель TE) → VPS-1 127.0.0.1:8090 → chat-app (podman -p 127.0.0.1:8090:8080)
```
- SSH-туннель = сырой TCP: **не буферизует** (ок для `text/event-stream`).
- Podman port-map = NAT: **не буферизует**.
- Риски: watchdog-рестарт туннеля (7-deploy/tunnel-watchdog.ps1) рвёт SSE → reconnect
  плагина обязан быть идемпотентным (Last-Event-ID). Half-open: ServerAliveInterval=30
  в туннеле достаточно, плагин должен иметь свой heartbeat-таймаут > 30с.

### TOBE (Caddy, после переключения маршрута)
```caddyfile
# Caddyfile: SSE-маршрут — без буферизации, без сжатия, длинный таймаут
reverse_proxy /chat/sse 127.0.0.1:8090 {
    flush_interval -1        # не буферизовать (критично для SSE)
    transport http {
        read_timeout 0       # нет read-таймаута для стрима
    }
}
# Сжатие: для text/event-stream отключить (encode off для этого маршрута)
```
- `flush_interval -1` — незамедлительный flush каждого чанка;
- Сжатие (gzip) для SSE выключить: добавляет буферизацию и латентность;
- Idle-таймаут > heartbeat-интервала эндпоинта (контракт: heartbeat из BE-172).

## Чек-лист выкатки (DO-160)

- [ ] Caddy-конфиг с `flush_interval -1` на SSE-маршруте (после переключения)
- [ ] Сжатие off для `text/event-stream`
- [ ] Idle/Read таймауты > heartbeat
- [ ] curl -N (no-buffer) тест: события приходят < 1с от отправки
- [ ] Обрыв туннеля → reconnect плагина с Last-Event-ID → нет дублей/потерь
- [ ] Half-open детект: ServerAliveInterval 30с + плагин heartbeat

## Метрики и наблюдаемость (DO-161)

- [ ] chat-app: gauge `chat_sse_active_streams` (метрика в /hc/metrics — зона BE)
- [ ] counter `chat_sse_reconnects_total`
- [ ] deploy-chat.sh: выкатка не рвёт потоки (graceful: drain старого пода после
      reconnect-окна или fast redeploy + плагин-retry)
- [ ] Дашборд Grafana: активные стримы + reconnect rate (существующий контур)

## Ранбуки инцидентов

- SSE молчит > 2×heartbeat: проверить туннель (watchdog-лог), curl -N живость,
  chat-app логи; reconnect-цикл плагина (лог DSH).
- Дубли событий: проверка Last-Event-ID в адаптере (BE-173), идемпотентность
  по messageId (S7).
