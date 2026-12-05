using System.Net.Http.Json;
using Booking.Api;
using Microsoft.Extensions.Caching.Memory;

namespace Booking.Services;

public sealed record CurrencyQuote(DateOnly Date, string Base, string Quote, decimal Rate);

public sealed class CurrencyService(IHttpClientFactory factory, IMemoryCache cache)
{
    public async Task<CurrencyQuote> QuoteAsync(string target, CancellationToken ct)
    {
        var key = $"currency:EUR:{target}";
        if (cache.TryGetValue<CurrencyQuote>(key, out var saved) && saved is not null) return saved;
        try
        {
            using var response = await factory.CreateClient("currency")
                .GetAsync($"rates?base=EUR&quotes={Uri.EscapeDataString(target)}", ct);
            if (response.IsSuccessStatusCode)
            {
                var values = await response.Content.ReadFromJsonAsync<CurrencyQuote[]>(cancellationToken: ct);
                var value = values?.FirstOrDefault(r => r.Base == "EUR" && r.Quote == target && r.Rate > 0);
                if (value is not null)
                {
                    cache.Set(key, value, TimeSpan.FromMinutes(15));
                    return value;
                }
            }
        }
        catch (HttpRequestException) { }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
        catch (System.Text.Json.JsonException) { }
        throw new DomainError(503, "Сервіс валютних курсів тимчасово недоступний.");
    }
}
