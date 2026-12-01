# Ansible: k3s-пилот (ADR-038 §4 строка 1a, гейты §3.4 3–4)

Инфраструктура тестового k3s-кластера на Orange Pi (домашний стенд, dev).
Прод/VPS-1 и podman-стек **не входят** в область этого инвентаря (ADR-038 §3.4 гейт 6 — отдельный шаг после stage).

## Инвентарь (факт 2026-12-01, не из плана!)

| Узел | IP | Роль k3s | ОС |
|---|---|---|---|
| `k3s-server` | 10.10.30.10 | control-plane, Ready | Orange Pi 1.2.0 Jammy (arm64) |
| `k3s-worker1` | 10.10.30.12 | agent, **NotReady (узел выключен)** | Debian 12 (arm64) |
| `pg-host` | 192.168.1.20 → уточнить в LAN 10.10.x | внешний PostgreSQL, вне кластера | — |

**Дельты план↔реальность (осознанные, согласованы с @AR 00:43 01.12):**

1. LAN = `10.10.30.x` (в плане владельца 192.168.1.x); worker называется `k3s-worker1`, не `k3s-worker-01`.
2. **k3s уже установлен и работает** (server 22 дня) — роль `k3s-server`/`k3s-agent` идемпотентны: установку пропускают, только проверяют/чинят состояние.
3. CI = GitHub (`release.yml` + buildx), registry = `ghcr.io/ekstrem`, ArgoCD repoURL = `Ekstrem/XDiary` — GitLab-шаги плана (§6.1–6.2) исключены.
4. Ingress — NodePort (30080/30443), MetalLB — отложенный кандидат после стабилизации.

## Структура

```
inventory/hosts.yml      — узлы и группы (k3s_servers / k3s_agents)
group_vars/all.yml       — версии, адреса; ТОКЕН k3s — только через env K3S_TOKEN
roles/base-os/           — swap off, cgroups v2, /etc/hosts, assert hostname/IP (сеть НЕ правим)
roles/k3s-server/        — установка k3s server, если ещё не установлен (skip при active)
roles/k3s-agent/         — установка k3s agent, если ещё не установлен
roles/traefik/           — Helm, NodePort 30080/30443, toleration на server-узел
roles/argocd/            — manifest + toleration patch
roles/monitoring/        — kube-prometheus-stack, tolerations
roles/postgres-external/ — Service ExternalName + Endpoints на pg-host
site.yml                 — пайплайн применения
```

## Секреты (AGENTS §6)

- Node-token k3s **в репо не хранится**: агент берёт `K3S_TOKEN` из env (экспортируется перед запуском), server-role читает token с самого узла.
- kubeconfig кластера не коммитится; для локального kubectl — `scp k3s-server:/etc/rancher/k3s/k3s.yaml` + правка server на `https://10.10.30.10:6443`.

## Control-node

Ansible запускается с WSL2/Ubuntu (на Windows-хосте) либо с самого `k3s-server`:
`sudo apt install ansible` — вопрос фиксируется в карточке пилота, выбор не влияет на содержимое ролей.

## Запуск (после карточки и включения worker)

```bash
cd 7-deploy/ansible
ansible-playbook -i inventory/hosts.yml site.yml --check --diff   # сначала dry-run (ADR-038 §3.4 гейт 2)
ansible-playbook -i inventory/hosts.yml site.yml
```

## Статус

- [x] Каркас (инвентарь, роли, site.yml) — WIP, ветка `role/do-apim-reboot-preflight`
- [ ] Worker `k3s-worker1` включён физически (@EX) и агент в Ready
- [ ] Dry-run по всему инвентарю чистый (`--check --diff`)
- [ ] Traefik/ArgoCD/monitoring задеплоены
- [ ] Вертикальный срез Journal (ADR-038 §3.4 гейт 3)
