# Деплой SneakerLab

В репозитории есть `Dockerfile` (multi-stage, .NET 10) и `render.yaml` для Render.
Контейнер слушает порт из переменной `PORT` (по умолчанию 8080) и использует SQLite,
поэтому для демонстрации не нужна внешняя база.

## Вариант 1. Koyeb (бесплатно, без карты)

1. Зарегистрируйтесь на <https://app.koyeb.com/> через GitHub.
2. **Create Service → GitHub** и выберите репозиторий `marathon868-dev/sneakers`.
3. Builder: **Dockerfile**, порт: **8080**.
4. Добавьте переменные окружения:
   - `Database__Provider=Sqlite`
   - `ASPNETCORE_ENVIRONMENT=Production`
5. Instance: **Free** → **Deploy**.

После сборки Koyeb выдаст публичный `https://*.koyeb.app`.

## Вариант 2. Render

В репозитории лежит `render.yaml` (Blueprint, free plan). В Render:
**New → Blueprint → подключить репозиторий** — настройки подхватятся автоматически.

> Бесплатный Render засыпает после простоя, первый запрос может грузиться около минуты.
> Из некоторых сетей РФ dashboard.render.com может быть недоступен.

## Вариант 3. Любой VPS / Docker

```bash
docker build -t sneakerlab .
docker run -d --name sneakerlab -p 8080:8080 \
  -e Database__Provider=Sqlite \
  -e ASPNETCORE_ENVIRONMENT=Production \
  sneakerlab
```

Открыть `http://SERVER_IP:8080`.

## Постоянная база PostgreSQL

SQLite в контейнере эфемерна: при пересборке/рестарте данные сбрасываются и
демо-данные импортируются заново. Для сохранения данных подключите PostgreSQL:

```
Database__Provider=Postgres
ConnectionStrings__Postgres=Host=...;Port=5432;Database=...;Username=...;Password=...
```

Схему и демо-данные можно залить из `database/dump.sql`.

## Важно

Вход в приложение сделан по логину без пароля — это требование учебного задания.
Не используйте публичный демо-стенд для реальных данных: любой посетитель может
войти как `admin` и изменить заказы/остатки.
