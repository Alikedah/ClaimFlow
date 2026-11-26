namespace ClaimFlow.Api.Auth;

internal static class SupportedMarkets
{
    public static string? CurrencyFor(string market) => market switch
    {
        "MY" => "MYR",
        "SG" => "SGD",
        _ => null
    };
}
