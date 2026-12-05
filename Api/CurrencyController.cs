using System.ComponentModel.DataAnnotations;
using Booking.Services;
using Microsoft.AspNetCore.Mvc;

namespace Booking.Api;

[ApiController, Route("api/rates")]
public sealed class CurrencyController(CurrencyService service) : ControllerBase
{
    [HttpGet("{currency}")]
    public Task<CurrencyQuote> Get([RegularExpression("USD|PLN|GBP|UAH")] string currency,
        CancellationToken ct) => service.QuoteAsync(currency, ct);
}
