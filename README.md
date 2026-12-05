# Бронювання ресурсів · ОК20

Наскрізний проєкт, тема 3.1. Моноліт для бронювання кімнат, робочих місць та обладнання.

## Етап 1

.NET 10, ASP.NET Core та SQLite через EF Core. Шари даних і сервісів відокремлені. ER-модель в [docs/er.md](docs/er.md).

```powershell
dotnet restore
dotnet run --no-launch-profile --urls http://localhost:5090
```

Перевірка стану — `GET http://localhost:5090/health`. Міграції застосовуються при запуску.
`ConnectionStrings__Booking` замінює стандартний рядок підключення `Data Source=data/booking.db`.

## Етап 2

CRUD ресурсів і бронювань, пагінація та фільтри. `GET /api/resources/{id}/availability?day=YYYY-MM-DD`
показує зайняті проміжки UTC. Бронювання скасовуються зі збереженням історії. Тригер SQLite
атомарно блокує перетини, включно з паралельними запитами. Пов’язані дані завантажуються через Include
і повертаються вкладеними DTO. Валідація та бізнес-помилки повертають ProblemDetails.
Історичний коміт цього етапу використовує локального демонстраційного користувача.

## Етап 3

Swagger UI доступний на `/swagger`, специфікація на `/swagger/v1/swagger.json`.
Інтеграційні тести запускаються командою `py tests/integration.py` після `dotnet build`.
Тести створюють тимчасову SQLite і звіряють стан БД після HTTP-запитів.
Фото приймаються через multipart поле `file` на `POST /api/resources/{id}/photo`.
Для Azure Blob задайте `Storage__AzureContainer` (HTTPS URL контейнера) та
`Storage__AzureSas` (окремий короткоживучий SAS з дозволами створення/запису й читання).
Для локальної розробки стандартний каталог `runtime/photos` задається через `Storage__Path`.
