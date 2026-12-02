# Grafana Dashboard Spec — Microservice Overview (ADR-037, реестр §4 строка 4)

> **Статус:** спецификация для @DO (создание дашбордов в Grafana, kube-prometheus-stack в k3s).
> **Источник:** запрос владельца 02.12 19:15.
> **Зона:** `04-architecture/` (@AR — правила и PromQL; @DO — реализация в Grafana).

---

## 1. Требования

| ID | Требование | Приоритет |
|----|-----------|-----------|
| D-01 | Выбор микросервиса из **dropdown-списка** (template variable) | P0 |
| D-02 | **RPS** (requests per second) по маршрутам и total | P0 |
| D-03 | **TPS** (успешные транзакции = 2xx/сек) отдельно от RPS | P0 |
| D-04 | **Доля ошибок** (5xx%, 4xx%, timeout) по маршрутам и total | P0 |
| D-05 | **Latency**: P50, P90, P95, P99 — гистограммы по маршрутам | P0 |
| D-06 | **Активные запросы** (in-flight) — gauge | P1 |
| D-07 | **CPU**: процесса и pod'а (limits vs usage) | P0 |
| D-08 | **Память**: Working Set, GC Heap (Gen0/1/2/LOH), Pod memory | P0 |
| D-09 | **GC**: collections/sec по генерациям, pause time | P1 |
| D-10 | **Thread Pool**: thread count, queue length, throughput | P1 |
| D-11 | **Kestrel**: connections (current, rate, queue, rejected) | P1 |
| D-12 | **Kubernetes**: pod restarts, container status, resource throttling | P0 |
| D-13 | **Heatmap**: latency по времени (route × time) | P1 |
| D-14 | **Сравнение версий**: метка `version` на all panels | P1 |

---

## 2. Template Variables

```yaml
# Выбор микросервиса (dropdown)
- name: service
  type: query
  datasource: Prometheus
  query: label_values(http_server_request_duration_seconds_count, service)
  refresh: on_dashboard_load
  includeAll: true
  multi: false

# Выбор маршрута (опционально, для детализации)
- name: route
  type: query
  datasource: Prometheus
  query: label_values(http_server_request_duration_seconds_bucket{service=~"$service"}, http_route)
  refresh: on_time_range_change
  includeAll: true
  multi: true

# Выбор экземпляра (pod'а)
- name: pod
  type: query
  datasource: Prometheus
  query: label_values(http_server_request_duration_seconds_count{service=~"$service"}, pod)
  refresh: on_dashboard_load
  includeAll: true
  multi: true
```

---

## 3. Layout — 6 строк

### Row 1: Service Health (overview)

| # | Panel | Type | PromQL | Notes |
|---|-------|------|--------|-------|
| 1 | **RPS** (total) | `timeseries` | `rate(http_server_request_duration_seconds_count{service=~"$service"}[5m])` | SUM по pod'ам |
| 2 | **TPS** (2xx only) | `timeseries` | `sum(rate(http_server_request_duration_seconds_count{service=~"$service", http_response_status_code=~"2.."}[5m]))` | Успешные = 2xx |
| 3 | **Error Rate %** | `gauge` | `100 * sum(rate(http_server_request_duration_seconds_count{service=~"$service", http_response_status_code=~"5.."}[5m])) / sum(rate(http_server_request_duration_seconds_count{service=~"$service"}[5m]))` | Красный >1% (ADR-037) |
| 4 | **P95 Latency** | `stat` | `histogram_quantile(0.95, rate(http_server_request_duration_seconds_bucket{service=~"$service"}[5m]))` | Красный >300ms (ADR-037) |
| 5 | **Active Requests** | `gauge` | `http_server_active_requests{service=~"$service"}` | In-flight |
| 6 | **Pod Status** | `stat` | `kube_pod_status_phase{pod=~"$pod", namespace="xdiary-pilot"}` | 1=Running |

### Row 2: Traffic Detail

| # | Panel | Type | PromQL | Notes |
|---|-------|------|--------|-------|
| 7 | **RPS по маршрутам** | `timeseries` (stacked) | `sum by (http_route) (rate(http_server_request_duration_seconds_count{service=~"$service"}[5m]))` | Top 10 routes |
| 8 | **RPS по методам** | `timeseries` | `sum by (http_method) (rate(http_server_request_duration_seconds_count{service=~"$service"}[5m]))` | GET/POST/PUT/DELETE |
| 9 | **Status Codes** | `timeseries` (stacked) | `sum by (http_response_status_code) (rate(http_server_request_duration_seconds_count{service=~"$service"}[5m]))` | 2xx/3xx/4xx/5xx |
| 10 | **Latency P50/P90/P95/P99** | `timeseries` (multi-line) | `histogram_quantile(0.50, rate(http_server_request_duration_seconds_bucket{service=~"$service", http_route=~"$route"}[5m]))` + `0.90`, `0.95`, `0.99` | 4 линии |
| 11 | **Latency Heatmap** | `heatmap` | `sum by (le) (increase(http_server_request_duration_seconds_bucket{service=~"$service"}[2m]))` | Распределение по времени |

### Row 3: Error Analysis

| # | Panel | Type | PromQL | Notes |
|---|-------|------|--------|-------|
| 12 | **5xx Rate** | `timeseries` | `sum by (http_route) (rate(http_server_request_duration_seconds_count{service=~"$service", http_response_status_code=~"5.."}[5m]))` | По маршрутам |
| 13 | **4xx Rate** | `timeseries` | `sum by (http_route) (rate(http_server_request_duration_seconds_count{service=~"$service", http_response_status_code=~"4.."}[5m]))` | По маршрутам |
| 14 | **Timeout Count** | `stat` | `sum(rate(http_server_request_duration_seconds_count{service=~"$service", http_response_status_code="504"}[5m]))` | 504 Gateway Timeout |
| 15 | **Slow Requests** (>500ms) | `timeseries` | `sum(rate(http_server_request_duration_seconds_bucket{service=~"$service", le="0.5"}[5m])) * -1 + sum(rate(http_server_request_duration_seconds_count{service=~"$service"}[5m]))` | Count > 500ms |

### Row 4: .NET Runtime

| # | Panel | Type | PromQL | Notes |
|---|-------|------|--------|-------|
| 16 | **CPU (process)** | `timeseries` | `rate(process_cpu_time_seconds_total{service=~"$service"}[5m]) * 100` | % от одного ядра |
| 17 | **Working Set** | `timeseries` | `process_memory_working_set_bytes{service=~"$service"}` | Bytes → MiB в unit |
| 18 | **GC Collections/sec** | `timeseries` (multi-line) | `rate(gc_collection_count{service=~"$service", generation="0"}[1m])` + `generation="1"` + `generation="2"` | 3 линии |
| 19 | **GC Heap Size** | `timeseries` | `sum by (generation) (dotnet_gc_heap_size_bytes{service=~"$service"})` | Gen0/1/2/LOH |
| 20 | **Thread Pool** | `timeseries` (multi-line) | `dotnet_threadpool_thread_count{service=~"$service"}` + `dotnet_threadpool_queue_length{service=~"$service"}` + `dotnet_threadpool_completed_items_count` | 3 линии |

### Row 5: Kestrel / Network

| # | Panel | Type | PromQL | Notes |
|---|-------|------|--------|-------|
| 21 | **Current Connections** | `timeseries` | `kestrel_current_connections{service=~"$service"}` | Gauge → timeseries |
| 22 | **Connection Rate** | `timeseries` | `rate(kestrel_connection_start_total{service=~"$service"}[1m])` | Новые/сек |
| 23 | **Queue Length** | `timeseries` | `kestrel_connection_queue_length{service=~"$service"}` | Должно быть ~0 |
| 24 | **Rejected** | `stat` | `increase(kestrel_rejected_connections_total{service=~"$service"}[1h])` | Должно быть 0 |

### Row 6: Kubernetes / Infra

| # | Panel | Type | PromQL | Notes |
|---|-------|------|--------|-------|
| 25 | **Pod Restarts** | `stat` | `increase(kube_pod_container_status_restarts_total{pod=~"$pod", namespace="xdiary-pilot"}[24h])` | Красный > 3 |
| 26 | **CPU: usage vs limit** | `timeseries` | `rate(container_cpu_usage_seconds_total{pod=~"$pod", namespace="xdiary-pilot"}[5m])` + `kube_pod_container_resource_limits{pod=~"$pod", resource="cpu"}` | 2 линии: usage/limit |
| 27 | **Memory: usage vs limit** | `timeseries` | `container_memory_working_set_bytes{pod=~"$pod", namespace="xdiary-pilot"}` + `kube_pod_container_resource_limits{pod=~"$pod", resource="memory"}` | 2 линии |
| 28 | **Network I/O** | `timeseries` | `rate(container_network_receive_bytes_total{pod=~"$pod", namespace="xdiary-pilot"}[5m])` + `rate(container_network_transmit_bytes_total{pod=~"$pod", namespace="xdiary-pilot"}[5m])` | RX/TX |

---

## 4. Alert Rules (из ADR-037 §3)

| Alert | PromQL | Threshold | Severity |
|-------|--------|-----------|----------|
| ServiceDown | `up{service=~"$service"} == 0` | 2 min | critical |
| ErrorRateHigh | `100 * (sum(rate(http_server_request_duration_seconds_count{service=~"$svc", http_response_status_code=~"5.."}[15m])) / sum(rate(http_server_request_duration_seconds_count{service=~"$svc"}[15m]))) > 1` | 15 min | warning |
| LatencyHigh | `histogram_quantile(0.95, rate(http_server_request_duration_seconds_bucket{service=~"$svc"}[15m])) > 0.3` | 15 min | warning |
| RSSHigh | `process_memory_working_set_bytes{service=~"$svc"} > 1610612736` | 5 min | warning |
| DiskHigh | `(1 - node_filesystem_avail_bytes / node_filesystem_size_bytes) > 0.85` | 5 min | warning |
| RestartLoop | `increase(kube_pod_container_status_restarts_total{pod=~"$pod"}[1h]) > 3` | 1h | critical |

---

## 5. Реализация

| Аспект | Рекомендация |
|--------|-------------|
| Dashboard JSON | хранить в `7-deploy/monitoring/dashboards/` (зона @DO), импорт в Grafana через ConfigMap/ Sidecar |
| Refresh | 30s (overview), 5m (heatmap) |
| Time range | default: -6h, selectable: -15m to -7d |
| Thresholds | Green→Yellow→Red на error rate и latency panels |
| Units | `req/s` для rate, `s` для latency, `bytes(IEC)` для memory, `percent` для ratios |
| Legend | `{{http_route}}` / `{{http_method}}` / `{{pod}}` — auto-formatted |
| Series overflow | limit 20, остальные в `+ Others` |

---

## 6. Заметки по метрикам

> **⚠️ Имена метрик зависят от экспортера** (BE-164: OTel + prometheus-net). Проверьте фактические имена через:
> ```bash
> kubectl exec -it deploy/journal -n xdiary-pilot -- curl -s localhost:8080/metrics | grep -E 'http_server|kestrel|process_runtime'
> ```

| Компонент | Возможные имена (OTel стандарт) | Альтернатива (prometheus-net) |
|----------|--------------------------------|------|
| HTTP server duration | `http_server_request_duration_seconds_*` | `http_request_duration_seconds_*` |
| Active requests | `http_server_active_requests` | `http_requests_in_progress` |
| Kestrel connections | `kestrel_*` | `kestrel_*` (совпадает) |
| .NET Runtime | `process_runtime_dotnet_*` | `dotnet_*` |
| Process CPU | `process_cpu_time_seconds_total` | `process_cpu_seconds_total` |
| Working Set | `process_memory_working_set_bytes` | `process_working_set_bytes` |

**Действие для @DO:** после первого деплоя BE-164 в stage/dev, снимите фактический список метрик и обновите PromQL в этой спеке.

---

*Автор: @AR, 2026-12-02. Спецификация для ADR-037 §4 строка 4 (дашборды).*
