using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Booking.Api;

public sealed class SwaggerDescriptions : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        operation.Summary = (context.MethodInfo.DeclaringType?.Name, context.MethodInfo.Name) switch
        {
            ("ResourcesController", "List") => "Каталог із пагінацією, пошуком і сортуванням",
            ("ResourcesController", "Get") => "Отримати ресурс і дані власника",
            ("ResourcesController", "Availability") => "Переглянути зайняті години за датою UTC",
            ("ResourcesController", "Create") => "Створити ресурс",
            ("ResourcesController", "Update") => "Оновити ресурс",
            ("ResourcesController", "Delete") => "Видалити ресурс без історії бронювань",
            ("ResourcesController", "UploadPhoto") => "Завантажити JPEG, PNG або WebP до 2 МБ",
            ("ResourcesController", "Photo") => "Отримати фото ресурсу",
            ("ReservationsController", "List") => "Переглянути історію бронювань",
            ("ReservationsController", "Get") => "Отримати бронювання з вкладеним ресурсом",
            ("ReservationsController", "Create") => "Забронювати вільний проміжок",
            ("ReservationsController", "Update") => "Змінити бронювання на розгляді",
            ("ReservationsController", "Confirm") => "Підтвердити бронювання",
            ("ReservationsController", "Cancel") => "Скасувати бронювання зі збереженням історії",
            ("AuthController", "Register") => "Зареєструвати обліковий запис клієнта",
            ("AuthController", "Login") => "Увійти й отримати пару токенів",
            ("AuthController", "Refresh") => "Оновити access і refresh токени",
            ("AuthController", "Logout") => "Відкликати поточний сеанс",
            ("AuthController", "Me") => "Отримати поточний профіль і роль",
            ("AuthController", "GitHubStart") => "Розпочати вхід через GitHub",
            ("AuthController", "GitHubComplete") => "Обміняти захищений зовнішній сеанс на токени",
            ("CurrencyController", "Get") => "Отримати курс EUR до обраної валюти",
            ("NoticesController", "List") => "Отримати сповіщення поточного користувача",
            ("ReviewsController", "Create") => "Залишити відгук після підтвердженого бронювання",
            ("AdminController", "Update") => "Змінити роль користувача й відкликати його сеанси",
            _ => operation.Summary ?? "Операція API"
        };
    }
}
