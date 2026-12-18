# Обрій · Бронювання ресурсів

Наскрізний проєкт ОК20, тема 3.1, семестр 7. Моноліт C# / ASP.NET Core 10, EF Core, SQLite
і вебклієнт HTML/CSS/JavaScript. Кімнати, робочі місця й обладнання бронюються за часовими проміжками.

## Запустити локально

Потрібні .NET SDK 10 і PowerShell. З кореня репозиторію виконайте:

```powershell
.\run-demo.ps1
```

Сценарій запускає [вебклієнт](http://localhost:5090), [Swagger](http://localhost:5090/swagger)
і [перевірку стану](http://localhost:5090/health). Він створює демонстраційну базу, застосовує міграції,
додає три ресурси та виводить у консоль згенеровані паролі адміністратора й менеджера.
Для клієнта використайте «Увійти → Створити акаунт». Параметр `-Port 5091` змінює порт.
Роль адміністратора відкриває керування користувачами, менеджера — власними ресурсами та заявками.

Для запуску без демосценарію задайте ключ через оточення:

```powershell
$bytes = New-Object byte[] 48
$rng = [Security.Cryptography.RandomNumberGenerator]::Create()
try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
$env:Auth__SigningKey = [Convert]::ToBase64String($bytes)
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet restore
dotnet run --no-launch-profile --urls http://localhost:5090
```

Стандартна база — `runtime/booking.db`, демонстраційна — `runtime/demo.db`.
Змінні оточення, налаштування GitHub OAuth, Azure Blob, HTTPS та ротація секретів описані
в [docs/security.md](docs/security.md). Зовнішня авторизація потребує власного GitHub OAuth App;
хмарне зберігання потребує контейнера Azure. Без них працюють звичайний вхід і локальні фото.

## Реальний вхід через GitHub

Зареєструйте OAuth App у GitHub Settings → Developer settings → OAuth Apps.
Homepage URL: https://localhost:7443. Callback URL: https://localhost:7443/signin-github.
На Windows запустіть `dotnet dev-certs https --trust`, потім `.\run-github-demo.ps1 -Configure`.
Введіть Client ID і Client Secret у локальному вікні. Облікові дані зберігаються у
`runtime/github-oauth.xml` із захистом Windows DPAPI та передаються застосунку через оточення.
Для повторного запуску достатньо `.\run-github-demo.ps1`. Відкрийте https://localhost:7443
і скористайтесь входом через GitHub. Скрипт використовує офіційні адреси GitHub.

## Етапи та перевірки

| Етап | Реалізація | Як перевірити |
|---|---|---|
| 1 | Git, аналіз коду, EF, шар репозиторію та сервісу | `/health`, чистий запуск і створення БД, [ER-модель](docs/er.md) |
| 2 | CRUD ресурсів і бронювань, вкладені DTO, фільтри, сортування, пагінація, ProblemDetails | Swagger і HTTP-тести. Пов’язані дані завантажуються через Include або проєкцію. SQLite-тригер гарантує відсутність перетину бронювань |
| 3 | OpenAPI, Swagger UI, перевірка HTTP і БД, завантаження фото | `/swagger`, `py tests/integration.py`; JPEG/PNG/WebP до 2 МБ |
| 4 | Транзакційний запис фонових повідомлень, кеш Frankfurter, індекс доступності | `/api/notices`, `/api/rates/USD`, [план і замір](docs/index.md) |
| 5 | Реєстрація та PBKDF2, JWT і ротація refresh-токена, відкликання сеансу | `/api/auth/login`, `/refresh` і `/logout` у групі Auth, перевірка 401 після виходу |
| 6 | RBAC, контроль власника, 401/403, CORS, HTTPS, CSP; зміни доступності через SSE | Тести ролей і паралельного бронювання, відкриття доступності у двох вікнах |
| 7 | GitHub authorization code flow з PKCE, CSRF для cookie-обміну, ліміти та DTO | Локальний HTTPS-тест, [налаштування зовнішнього входу](docs/security.md) |

Логіка роботи зі слотами використовує UTC. Поля введення часу у браузері показують місцевий час.
Скасування зберігає історію. Одна заявка, що очікує, блокує слот до скасування.
Фонові повідомлення зберігаються у БД перед відповіддю й публікуються окремим виконавцем.
Браузер тримає локальні токени в пам’яті вкладки. Після повного перезавантаження сторінки потрібно увійти знову.

```powershell
dotnet build
py -X utf8 tests/integration.py
py -X utf8 tests/acceptance.py
py -X utf8 tests/index_plan.py
git log --oneline
```

Тестам потрібен Python 3.10+ без сторонніх бібліотек і локальний сертифікат `dotnet dev-certs https`
для OAuth-тесту. Обидва HTTP-набори піднімають окремий процес і тимчасову SQLite, а acceptance
імітує відповіді провайдера GitHub та курси. Послідовність демонстрації міститься в
[docs/defense.md](docs/defense.md).
