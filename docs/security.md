# Безпека та розгортання

## Змінні оточення

| Змінна | Призначення |
|---|---|
| ASPNETCORE_ENVIRONMENT | Development для локальної розробки або Production |
| ASPNETCORE_URLS | Адреси Kestrel |
| ConnectionStrings__Booking | SQLite; каталог файлу має існувати |
| Auth__SigningKey | Base64 мінімум 32 випадкових байтів |
| Bootstrap__AdminEmail / Bootstrap__AdminPassword | Перший адміністратор |
| Bootstrap__ManagerEmail / Bootstrap__ManagerPassword | Перший менеджер |
| GitHub__ClientId / GitHub__ClientSecret | Облікові дані GitHub OAuth App |
| Storage__AzureContainer / Storage__AzureSas | Приватний контейнер Azure Blob та SAS |
| Storage__Path | Локальна папка, стандартно runtime/photos |
| Cors__Origins__0 … | Дозволені джерела окремого клієнта |
| Currency__BaseUrl | Адреса Frankfurter v2 |
| Demo__Enabled | Наповнення каталогу в Development |

Для локальної HTTPS-демонстрації довірте сертифікату `dotnet dev-certs https --trust` та використайте
`dotnet run --no-launch-profile --urls "https://localhost:7443;http://localhost:7090"`.
Для production налаштуйте довірений сертифікат Kestrel, постійний диск для SQLite і ключів Data Protection,
використайте HTTPS-адресу в GitHub OAuth App й обмежте доступ до файлового сховища.
Опції налаштувань передаються через оточення процесу або менеджер секретів.

## OAuth GitHub

Створіть GitHub OAuth App. Для запуску за прикладом homepage URL — `https://localhost:7443`,
authorization callback URL — `https://localhost:7443/signin-github`. Задайте дві змінні GitHub
та перезапустіть сервер. Middleware виконує authorization code flow з state, PKCE і correlation cookie.
Токен GitHub використовується тільки для ідентифікації через /user. Прив’язка йде за незмінним id GitHub.
Локальна роль нового користувача — client. Збіг електронної адреси не об’єднує облікові записи.
Після callback короткоживуча Secure/HttpOnly cookie обмінюється на локальні токени через POST
з перевіркою CSRF-токена. Cookie видаляється. Бізнес-операції використовують тільки явний Bearer.

## Ротація й перевірки

- JWT-ключ замінюється в менеджері секретів із перезапуском. Старі JWT перестають діяти.
  За компрометації відкличте активні рядки Sessions у контрольованому режимі обслуговування.
- GitHub Secret і SAS для Azure ротуються у відповідних провайдерах. Розгорніть нові значення,
  перевірте підключення і відкличте старі. Обмежуйте дозвіл SAS до читання та створення/запису.
- Паролі початкових облікових записів використовуються тільки під час їх створення. Видаліть
  bootstrap-значення з оточення після першого запуску. У production зберігайте секрети
  в менеджері секретів, а SQLite і файли Data Protection — з обмеженням доступу процесу.
- DTO не приймають сторонні поля. EF параметризує запити. Вебклієнт вставляє введений текст через
  textContent, CSP обмежує скрипти. API повертає ProblemDetails без стеків і секретів.
- Ліміти Kestrel, multipart і MIME застосовуються до завантаження фото. Сервер генерує імена файлів.
- Ліміти запитів охоплюють вхід, реєстрацію, refresh і OAuth. Крос-джерельний доступ задається явно.
