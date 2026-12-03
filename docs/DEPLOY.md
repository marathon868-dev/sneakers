# Деплой SneakerLab

В репозитории есть `Dockerfile` (multi-stage, .NET 10). Контейнер использует SQLite
и слушает порт из переменной `PORT` (по умолчанию 8080), поэтому для демонстрации
не нужна внешняя база.

## Вариант 1. Hugging Face Spaces (бесплатно, без карты)

Готовые файлы лежат в `deploy/huggingface/`:

- `Dockerfile` — клонирует публичный репозиторий и собирает приложение, слушает порт 7860;
- `README.md` — карточка Space с обязательным frontmatter (`sdk: docker`, `app_port: 7860`).

Порядок:

1. Зарегистрируйтесь на <https://huggingface.co/join>.
2. Создайте токен типа **Write**: <https://huggingface.co/settings/tokens>.
3. Создайте Space и запушьте туда файлы:

```bash
TOKEN=...            # токен HF
USER=...             # логин HF
curl -X POST https://huggingface.co/api/repos/create \
  -H "Authorization: Bearer $TOKEN" \
  -d "{\"name\":\"sneakerlab\",\"type\":\"space\",\"sdk\":\"docker\",\"private\":false}"

git init hf-space && cd hf-space
cp ../deploy/huggingface/Dockerfile ../deploy/huggingface/README.md .
git add . && git commit -m "SneakerLab demo"
git push https://$USER:$TOKEN@huggingface.co/spaces/$USER/sneakerlab main
```

Адрес будет `https://<USER>-sneakerlab.hf.space`. Первая сборка занимает 5–10 минут,
статус виден на странице Space. Бесплатный Space засыпает после 48 часов без запросов
и просыпается при первом открытии.

Данные SQLite живут в `/tmp` и пересоздаются при рестарте контейнера — для демо это
плюс: база всегда в исходном состоянии.

## Вариант 2. Render

В репозитории лежит `render.yaml` (Blueprint, free plan). В Render:
**New → Blueprint → подключить репозиторий** — настройки подхватятся автоматически.
Либо через API: `POST https://api.render.com/v1/services` с типом `web_service`,
`plan: free`, `env: docker`.

> Бесплатный Render засыпает после простоя, первый запрос может грузиться около минуты.
> Из некоторых сетей РФ dashboard.render.com недоступен.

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
