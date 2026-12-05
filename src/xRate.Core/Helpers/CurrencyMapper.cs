using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using xRate.Core.Currencies;

namespace xRate.Core.Helpers;

public class CurrencyItem
{
    public string IsoCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Symbol { get; set; } = string.Empty;
    public string Emoji { get; set; } = string.Empty;

    /// <summary>Fiat, metal or crypto (Fiat by default).</summary>
    public CurrencyKind Kind { get; set; } = CurrencyKind.Fiat;

    public bool IsEmoji => !string.IsNullOrEmpty(Emoji);

    /// <summary>
    /// Flag file name without extension ("eu", "us"), from <see cref="CurrencyMapper.GetFlagCode"/>.
    /// Null when the asset has no country flag (metals, cryptos, unknown codes): the UI then shows
    /// <see cref="Emoji"/> (always set for metals and cryptos) or the neutral "xx" flag.
    /// </summary>
    public string? FlagCode => CurrencyMapper.GetFlagCode(IsoCode);

    public string FlagPath
    {
        get
        {
            if (IsEmoji) return "ms-appx:///Assets/Flags/xx.png";
            return $"ms-appx:///Assets/Flags/{FlagCode ?? "xx"}.png";
        }
    }
    public override string ToString() => IsoCode;
}

public static class CurrencyMapper
{
    private static readonly Dictionary<string, string> _symbolMap = new(StringComparer.OrdinalIgnoreCase)
    {
        { "€", "EUR" },
        { "$", "USD" },
        { "£", "GBP" },
        { "¥", "JPY" },
        { "₪", "ILS" },
        { "₺", "TRY" },
        { "₽", "RUB" },
        { "฿", "THB" },
        { "₫", "VND" },
        { "₩", "KRW" },
        { "₱", "PHP" },
        { "₴", "UAH" },
        { "₸", "KZT" },
        { "₡", "CRC" },
        { "₹", "INR" },
        { "৳", "BDT" },
        { "៛", "KHR" },
        { "₭", "LAK" },
        { "₲", "PYG" },
        { "₦", "NGN" },
        { "₵", "GHS" },
        { "ƒ", "ANG" },
        { "﷼", "IRR" },
        { "kr", "SEK" },
        { "zł", "PLN" },
        { "A$", "AUD" },
        { "C$", "CAD" },
        { "S$", "SGD" },
        { "U$", "UYU" },
        { "R$", "BRL" },
        { "Bs", "VES" }
    };

    private static readonly string[] RawCurrencies =
    {
        "AED - United Arab Emirates Dirham", "AFN - Afghan Afghani", "ALL - Albanian Lek",
        "AMD - Armenian Dram", "ANG - Netherlands Antillean Guilder", "AOA - Angolan Kwanza",
        "ARS - Argentine Peso", "AUD - Australian Dollar", "AWG - Aruban Florin",
        "AZN - Azerbaijani Manat", "BAM - Bosnia-Herzegovina Convertible Mark", "BBD - Barbadian Dollar",
        "BDT - Bangladeshi Taka", "BHD - Bahraini Dinar", "BIF - Burundian Franc",
        "BMD - Bermudan Dollar", "BND - Brunei Dollar", "BOB - Bolivian Boliviano",
        "BRL - Brazilian Real", "BSD - Bahamian Dollar", "BTN - Bhutanese Ngultrum",
        "BWP - Botswanan Pula", "BYN - Belarusian Ruble", "BZD - Belize Dollar",
        "CAD - Canadian Dollar", "CDF - Congolese Franc", "CHF - Swiss Franc",
        "CLP - Chilean Peso", "CNH - Chinese Yuan (Offshore)", "CNY - Chinese Yuan",
        "COP - Colombian Peso", "CRC - Costa Rican Colón", "CUP - Cuban Peso",
        "CVE - Cape Verdean Escudo", "CZK - Czech Koruna", "DJF - Djiboutian Franc",
        "DKK - Danish Krone", "DOP - Dominican Peso", "DZD - Algerian Dinar",
        "EGP - Egyptian Pound", "ERN - Eritrean Nakfa", "ETB - Ethiopian Birr",
        "EUR - Euro", "FJD - Fijian Dollar", "FKP - Falkland Islands Pound",
        "GBP - British Pound", "GEL - Georgian Lari", "GGP - Guernsey Pound",
        "GHS - Ghanaian Cedi", "GIP - Gibraltar Pound", "GMD - Gambian Dalasi",
        "GNF - Guinean Franc", "GTQ - Guatemalan Quetzal", "GYD - Guyanaese Dollar",
        "HKD - Hong Kong Dollar", "HNL - Honduran Lempira", "HTG - Haitian Gourde",
        "HUF - Hungarian Forint", "IDR - Indonesian Rupiah", "ILS - Israeli New Shekel",
        "IMP - Manx Pound", "INR - Indian Rupee", "IQD - Iraqi Dinar",
        "IRR - Iranian Rial", "ISK - Icelandic Króna", "JEP - Jersey Pound",
        "JMD - Jamaican Dollar", "JOD - Jordanian Dinar", "JPY - Japanese Yen",
        "KES - Kenyan Shilling", "KGS - Kyrgystani Som", "KHR - Cambodian Riel",
        "KMF - Comorian Franc", "KRW - South Korean Won", "KWD - Kuwaiti Dinar",
        "KYD - Cayman Islands Dollar", "KZT - Kazakhstani Tenge", "LAK - Laotian Kip",
        "LBP - Lebanese Pound", "LKR - Sri Lankan Rupee", "LRD - Liberian Dollar",
        "LSL - Lesotho Loti", "LYD - Libyan Dinar", "MAD - Moroccan Dirham",
        "MDL - Moldovan Leu", "MGA - Malagasy Ariary", "MKD - Macedonian Denar",
        "MMK - Myanmar Kyat", "MNT - Mongolian Tugrik", "MOP - Macanese Pataca",
        "MRU - Mauritanian Ouguiya", "MUR - Mauritian Rupee", "MVR - Maldivian Rufiyaa",
        "MWK - Malawian Kwacha", "MXN - Mexican Peso", "MYR - Malaysian Ringgit",
        "MZN - Mozambican Metical", "NAD - Namibian Dollar", "NGN - Nigerian Naira",
        "NIO - Nicaraguan Córdoba", "NOK - Norwegian Krone", "NPR - Nepalese Rupee",
        "NZD - New Zealand Dollar", "OMR - Omani Rial", "PAB - Panamanian Balboa",
        "PEN - Peruvian Sol", "PGK - Papua New Guinean Kina", "PHP - Philippine Peso",
        "PKR - Pakistani Rupee", "PLN - Polish Zloty", "PYG - Paraguayan Guarani",
        "QAR - Qatari Rial", "RON - Romanian Leu", "RSD - Serbian Dinar",
        "RUB - Russian Ruble", "RWF - Rwandan Franc", "SAR - Saudi Riyal",
        "SBD - Solomon Islands Dollar", "SCR - Seychellois Rupee", "SDG - Sudanese Pound",
        "SEK - Swedish Krona", "SGD - Singapore Dollar", "SHP - St. Helena Pound",
        "SLE - Sierra Leonean Leone", "SOS - Somali Shilling", "SRD - Surinamese Dollar",
        "SSP - South Sudanese Pound", "STN - São Tomé and Príncipe Dobra",
        "SVC - Salvadoran Colón", "SYP - Syrian Pound", "SZL - Swazi Lilangeni",
        "THB - Thai Baht", "TJS - Tajikistani Somoni", "TMT - Turkmenistani Manat",
        "TND - Tunisian Dinar", "TOP - Tongan Paʻanga", "TRY - Turkish Lira",
        "TTD - Trinidad and Tobago Dollar", "TWD - New Taiwan Dollar", "TZS - Tanzanian Shilling",
        "UAH - Ukrainian Hryvnia", "UGX - Ugandan Shilling", "USD - US Dollar",
        "UYU - Uruguayan Peso", "UZS - Uzbekistan Som", "VES - Venezuelan Bolívar",
        "VND - Vietnamese Dong", "VUV - Vanuatu Vatu", "WST - Samoan Tala",
        "XAF - CFA Franc BEAC", "XAG - Silver Ounce", "XAU - Gold Ounce",
        "XCD - East Caribbean Dollar", "XOF - CFA Franc BCEAO", "XPF - CFP Franc",
        "YER - Yemeni Rial", "ZAR - South African Rand", "ZMW - Zambian Kwacha",
        "ZWG - Zimbabwean Gold"
    };

    /// <summary>Precious metals (troy ounce), in addition to XAU and XAG listed above.</summary>
    private static readonly string[] RawMetals =
    {
        "XPD - Palladium Ounce", "XPT - Platinum Ounce"
    };

    /// <summary>Crypto assets served by Frankfurter /currencies (names from the API).</summary>
    private static readonly string[] RawCryptos =
    {
        "AAVE - Aave", "ADA - Cardano", "ALGO - Algorand", "APT - Aptos", "ARB - Arbitrum",
        "ATOM - Cosmos", "AVAX - Avalanche", "AXS - Axie Infinity", "BCH - Bitcoin Cash",
        "BTC - Bitcoin", "CHZ - Chiliz", "CRV - Curve DAO", "DOT - Polkadot", "ENA - Ethena",
        "ETC - Ethereum Classic", "ETH - Ethereum", "FIL - Filecoin", "HBAR - Hedera",
        "ICP - Internet Computer", "LINK - Chainlink", "LTC - Litecoin", "MANA - Decentraland",
        "NEAR - NEAR Protocol", "ONDO - Ondo", "POL - Polygon", "SNX - Synthetix", "SOL - Solana",
        "SUI - Sui", "UNI - Uniswap", "USDC - USD Coin", "USDT - Tether", "XLM - Stellar",
        "XRP - XRP", "XTZ - Tezos", "ZEC - Zcash"
    };

    private static readonly HashSet<string> MetalCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        "XAU", "XAG", "XPT", "XPD"
    };

    /// <summary>
    /// Emoji shown instead of a flag. Every metal and crypto gets one (fallback: 🪙),
    /// since they have no country flag (see <see cref="GetFlagCode"/>).
    /// </summary>
    private static readonly Dictionary<string, string> EmojiMap = new(StringComparer.OrdinalIgnoreCase)
    {
        { "XAU", "🥇" },
        { "XAG", "🥈" },
        { "BTC", "₿" },
        { "ETH", "Ξ" }
    };

    private const string DefaultAssetEmoji = "🪙";

    public static readonly List<CurrencyItem> SupportedCurrencies;

    private static readonly HashSet<string> _knownCodes;

    static CurrencyMapper()
    {
        var reverseSymbolMap = _symbolMap
            .GroupBy(kvp => kvp.Value)
            .ToDictionary(
                g => g.Key,
                g => string.Join(", ", g.Select(kvp => kvp.Key).Distinct())
            );

        var fiatAndMetals = RawCurrencies.Concat(RawMetals)
            .Select(c => (Raw: c, IsCrypto: false));
        var cryptos = RawCryptos.Select(c => (Raw: c, IsCrypto: true));

        SupportedCurrencies = fiatAndMetals.Concat(cryptos).Select(entry =>
        {
            int separator = entry.Raw.IndexOf(" - ", StringComparison.Ordinal);
            string iso = entry.Raw.Substring(0, separator);
            string name = entry.Raw.Substring(separator + 3);
            string symbol = reverseSymbolMap.TryGetValue(iso, out var symbols) ? symbols : "";

            CurrencyKind kind = entry.IsCrypto ? CurrencyKind.Crypto
                : MetalCodes.Contains(iso) ? CurrencyKind.Metal
                : CurrencyKind.Fiat;

            string emoji = EmojiMap.TryGetValue(iso, out var e) ? e
                : kind == CurrencyKind.Fiat ? ""
                : DefaultAssetEmoji;

            return new CurrencyItem
            {
                IsoCode = iso,
                Name = name,
                Symbol = symbol,
                Emoji = emoji,
                Kind = kind
            };
        })
        .OrderBy(c => c.IsoCode, StringComparer.Ordinal)
        .ToList();

        _knownCodes = new HashSet<string>(
            SupportedCurrencies.Select(c => c.IsoCode), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>True when <paramref name="code"/> (case-insensitive) is in <see cref="SupportedCurrencies"/>.</summary>
    public static bool IsKnownCode(string? code) =>
        !string.IsNullOrEmpty(code) && _knownCodes.Contains(code);

    /// <summary>
    /// Flag file name (without extension) for a currency code, from an explicit table
    /// (e.g. "EUR" → "eu", "USD" → "us"). Returns null for assets without a country flag:
    /// metals, cryptos, unknown codes. See <see cref="CurrencyItem.FlagCode"/>.
    /// </summary>
    public static string? GetFlagCode(string? code) => CurrencyFlagTable.Get(code);

    /// <summary>
    /// Every currency code that has a country flag (see <see cref="GetFlagCode"/>), sorted, including codes outside
    /// <see cref="SupportedCurrencies"/> (KPW, XCG...). With <see cref="SupportedCurrencies"/>, the set of codes that
    /// get an icon (flag or token).
    /// </summary>
    public static IReadOnlyList<string> FlaggedCodes => _flaggedCodes.Value;

    private static readonly Lazy<IReadOnlyList<string>> _flaggedCodes = new(() =>
        CurrencyFlagTable.Codes.Order(StringComparer.Ordinal).ToArray());

    /// <summary>
    /// Turns a user input into a currency code: known symbol ("€" → "EUR"), known code of 3 to 5
    /// letters kept whole ("usdt" → "USDT"), longest known code at the start of the input
    /// ("EURO" → "EUR", "USDT - Tether" → "USDT"), otherwise the first 3 characters in uppercase.
    /// </summary>
    public static string Normalize(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        string cleanInput = input.Trim();

        if (_symbolMap.TryGetValue(cleanInput, out var code))
            return code;

        if (cleanInput.Length >= CurrencyCode.MinLength)
        {
            // Codes longer than 3 letters (USDT, AAVE...): longest known prefix of ASCII letters.
            int letters = 0;
            while (letters < cleanInput.Length && letters < CurrencyCode.MaxLength
                   && char.IsAsciiLetter(cleanInput[letters]))
            {
                letters++;
            }

            for (int length = letters; length > CurrencyCode.MinLength; length--)
            {
                string candidate = cleanInput.Substring(0, length);
                if (_knownCodes.Contains(candidate)) return candidate.ToUpperInvariant();
            }

            return cleanInput.Substring(0, 3).ToUpper();
        }

        return cleanInput.ToUpper();
    }
}