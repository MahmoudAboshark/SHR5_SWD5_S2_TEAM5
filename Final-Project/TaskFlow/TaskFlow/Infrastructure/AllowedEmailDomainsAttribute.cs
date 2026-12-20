using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace TaskFlow.Infrastructure
{
    // Accepts only e-mail addresses whose domain is one of the allowed providers.
    // Server side: ValidationAttribute. Browser side: IClientModelValidator + email-domain-validation.js.
    // Use it INSTEAD of [EmailAddress] (it also checks the basic address shape).
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
    public sealed class AllowedEmailDomainsAttribute : ValidationAttribute, IClientModelValidator
    {
        public static readonly string[] Domains = { "gmail.com", "yahoo.com", "outlook.com", "icloud.com" };

        // Login page: short message
        public const string ShortMessage = "Please enter a valid email address.";

        // Register page: tells the user which domains are accepted
        public const string DomainsMessage =
            "Email must be a gmail.com, yahoo.com, outlook.com or icloud.com address.";

        // Default is the short message; pass ErrorMessage = DomainsMessage to override it
        public AllowedEmailDomainsAttribute()
        {
            ErrorMessage = ShortMessage;
        }

        public override bool IsValid(object? value)
        {
            // Empty values are left to [Required]
            if (value is null) return true;
            if (value is not string text) return false;
            if (string.IsNullOrWhiteSpace(text)) return true;

            return IsAllowed(text);
        }

        public static bool IsAllowed(string email)
        {
            var trimmed = email.Trim();

            var at = trimmed.IndexOf('@');
            if (at <= 0 || at != trimmed.LastIndexOf('@') || at == trimmed.Length - 1) return false;
            if (trimmed.Any(char.IsWhiteSpace)) return false;

            // Exact domain match (so "evilgmail.com" and "mail.gmail.com" are rejected)
            var domain = trimmed[(at + 1)..];
            return Domains.Contains(domain, StringComparer.OrdinalIgnoreCase);
        }

        public void AddValidation(ClientModelValidationContext context)
        {
            Merge(context.Attributes, "data-val", "true");
            Merge(context.Attributes, "data-val-alloweddomains",
                FormatErrorMessage(context.ModelMetadata.GetDisplayName()));
            Merge(context.Attributes, "data-val-alloweddomains-domains", string.Join(",", Domains));
            Merge(context.Attributes, "inputmode", "email"); // e-mail keyboard on phones
        }

        private static void Merge(IDictionary<string, string> attributes, string key, string value)
        {
            if (!attributes.ContainsKey(key))
            {
                attributes.Add(key, value);
            }
        }
    }
}