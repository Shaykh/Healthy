using Healthy.Billing.Domain;
using Microsoft.Extensions.Options;

namespace Healthy.Billing.Application.IntegrationEvents;

/// <summary>
/// Options du brouillon de facture créé automatiquement à la fin d'un rendez-vous
/// (section <c>Billing:DraftInvoice</c>). Validées au démarrage de l'application.
/// </summary>
public sealed class DraftInvoiceOptions
{
    /// <summary>Nom de la section de configuration.</summary>
    public const string SectionName = "Billing:DraftInvoice";

    /// <summary>Devise du brouillon (code ISO 4217) ; XOF par défaut.</summary>
    public string Currency { get; set; } = MonetaryRules.DefaultCurrency;

    /// <summary>Montant initial du brouillon ; 0 par défaut.</summary>
    public decimal DefaultAmount { get; set; }
}

/// <summary>
/// Validation de <see cref="DraftInvoiceOptions"/> : devise renseignée (10 caractères au plus), montant positif ou nul,
/// et même règle de précision que les commandes (un montant XOF n'a pas de décimales, D20).
/// </summary>
public sealed class DraftInvoiceOptionsValidator : IValidateOptions<DraftInvoiceOptions>
{
    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, DraftInvoiceOptions options)
    {
        var failures = new List<string>();

        if (string.IsNullOrWhiteSpace(options.Currency))
            failures.Add($"{DraftInvoiceOptions.SectionName}:Currency is required.");
        else if (options.Currency.Trim().Length > 10)
            failures.Add($"{DraftInvoiceOptions.SectionName}:Currency cannot exceed 10 characters.");

        if (options.DefaultAmount < 0)
            failures.Add($"{DraftInvoiceOptions.SectionName}:DefaultAmount cannot be negative.");
        else if (!MonetaryRules.HasValidPrecision(options.DefaultAmount, options.Currency))
            failures.Add($"{DraftInvoiceOptions.SectionName}:DefaultAmount: {MonetaryRules.XofDecimalsMessage}");

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
