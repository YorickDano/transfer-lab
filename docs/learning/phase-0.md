# Phase 0 — Фундамент

## Think first (до кода)

### 1. Зачем MongoDB в режиме `replica set` для нашей задачи?
- **Моя гипотеза:** под капотом создаётся несколько нод с копиями коллекций; запись идёт в `primary`-ноду, а при её падении другая нода становится `primary`.
- **Что узнал после разбора:** для отказоустойчивости в продакшене это действительно так, но локально нам нужен `replica set` (даже из 1 ноды) ради `oplog` — без него в MongoDB не работают многодокументные транзакции и `change streams`, которые понадобятся для `outbox` в Фазе 4.

### 2. Что такое `partition` и `consumer group`, и что будет при 1 `partition` и 3 `consumer`-ах?
- **Моя гипотеза:** возможно, `partition` — это сам топик, а `consumer group` — три клиента, которые подписаны и вместе слушают топик.
- **Что узнал после разбора:** `topic` — логический канал, а `partition` — физическая упорядоченная очередь внутри топика (порядок гарантируется только внутри одной `partition`). В рамках одной `consumer group` одну `partition` читает максимум 1 `consumer`, поэтому при `1 partition` и `3 consumer`-ах работать будет 1, а 2 будут простаивать (`idle`) как резерв.

## Что сделал и что понял по итогам Фазы 0
- **Solution & сборка:** подняли `TransferLab.sln` на `.NET 10` (`global.json` + `Directory.Build.props` с `Nullable=enable` и `TreatWarningsAsErrors=true`) и CI в GitHub Actions.
- **Kafka (KRaft & Confluent.Kafka):**
  - В KRaft одна нода совмещает `broker` и `controller` (ZooKeeper больше не нужен).
  - В Docker нужны два listener-а (`INTERNAL` для контейнеров, `EXTERNAL` для хоста).
  - `AutoOffsetReset.Earliest` читает с начала для новой `consumer group`, `Latest` — только новые сообщения после подключения.
  - `EnableAutoCommit = false` + ручной `Commit` после обработки — основа `at-least-once`.
  - Consumer не создаёт несуществующий топик сам — топики нужно создавать явно (`AdminClient` / IaC).
- **MongoDB (`replica set`):**
  - Многодокументные транзакции (атомарность — «всё или ничего») требуют `replica set` с `oplog`.
  - В реальном коде `MongoClient` регистрируется как `Singleton`.
- **Тесты vs локальная инфраструктура:**
  - `deploy/docker-compose.yml` — для ручной разработки и UI (Kafka UI, Prometheus, Grafana).
  - `Testcontainers` + xUnit `ICollectionFixture` — `dotnet test` сам поднимает чистые временные контейнеры на случайных портах и удаляет их после прогона (и в CI тоже).

## Вопросы и сложности
<!-- Что показалось неочевидным или вызвало затруднения -->
