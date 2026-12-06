# Phase 1 — Доменная модель и state machine

## Think first (до кода)

### 1. Какие состояния реально нужны?
- **Моя гипотеза:** вместо `FundsReserving / FundsReserved` понятнее термины pay-in / `Submitted` (pay-in получили от sender, но ещё не выплатили recipient) / payout + нужна явная отмена `Cancelled`.
- **Что закрепили в `GLOSSARY.md`:**
  - Happy path: `Created → PayinPending → Submitted → PayoutPending → Paid`.
  - До pay-in: `Created → Rejected` / `Cancelled`; `PayinPending → PayinFailed`.
  - После pay-in (`Submitted`): отмена уже требует возврата средств → `Refunding → Refunded`.
  - Отказ партнёра: `PayoutPending → PayoutFailed → Refunding → Refunded`.
  - Неопределённый исход (таймаут): `PayoutPending` или `Refunding` → `ManualReview` → `Paid` / `Refunding` / повторный `PayoutPending`.

### 2. Зачем промежуточные `PayinPending` и `PayoutPending`?
- **Моя гипотеза:** за взятие денег и выплату отвечают внешние сервисы-посредники; мы переводим статус только когда они подтвердят действие.
- **Что добавил к пониманию:** `Pending`-статусы также дают переживание падений и таймауты — после рестарта система по БД сразу видит, что команда уже была отправлена и нужно ждать ответа или отслеживать таймаут, а не отправлять заново вслепую.

### 3. Почему при таймауте `ManualReview`, а не авто-`Refunding`, и какие состояния терминальные?
- **Моя гипотеза:** провайдер мог не ответить из-за сбоя или техработ, поэтому нужен ручной разбор (`Paid`, `Refunding` или повторный `PayoutPending`). Нет выхода из `Cancelled`, `Paid`, `Refunded`.
- **Что добавил к пониманию:** таймаут ≠ отказ — партнёр мог уже выплатить recipient-у, и авто-возврат привёл бы к двойной потере. К терминальным состояниям кроме `Cancelled`, `Paid`, `Refunded` относятся также `Rejected` и `PayinFailed`.

## Что сделали в Фазе 1
- Зафиксировали доменный словарь в `GLOSSARY.md` (по `domain-modeling`).
- Реализовали чистый домен в `TransferLab.Domain` без инфраструктурных зависимостей через вертикальные TDD-срезы (`red → green`):
  - `Money` (`sealed record` + `decimal` + валидация по активному списку ISO-4217 через `FrozenSet<string>`, защита от `default(struct)` и смешивания валют).
  - `TransferId` (`sealed record` над `Guid`, запрет `Guid.Empty`).
  - `Transfer` aggregate — глубокий модуль: таблица переходов спрятана внутри, состояние меняется только через доменные методы, каждый переход увеличивает `Version` и кладёт событие в `DomainEvents`.
  - 155 unit-тестов, включая матричную проверку всех 116 запрещённых переходов через публичный интерфейс `Transfer`.

## Explain-back и выводы
- **Граница отмены (`Cancel`):** до pay-in (`Created`) → сразу `Cancelled`; после pay-in (`Submitted`) → возврат денег (`Refunding → Refunded`); в транзитных состояниях (`PayinPending` / `PayoutPending`) отмена запрещена.
- **Зачем `DomainEvents` в памяти вместо прямой отправки в Kafka:** защита от проблемы двойной записи (dual-write) — если отправить событие в Kafka до сохранения в БД и БД упадёт, в Kafka уйдёт новый статус, а в БД застрянет старый. События из агрегата пойдут в коллекцию `outbox` в одной Mongo-транзакции с самим `Transfer`.
- **Зачем `Version`:** Optimistic Concurrency Control в MongoDB (`WHERE _id = id AND Version == expected`). Если два потока одновременно прочитали один перевод и пытаются выполнить разные операции (например, `DispatchPayout` и `Cancel`), запишется только первый, второй получит конфликт вместо потери данных и двойной траты.
- **Готово к Фазе 2** (TransferApi, MongoDB, идемпотентность).
