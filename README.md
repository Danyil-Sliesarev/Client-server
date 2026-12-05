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
