namespace xRate.Core.Currencies;

/// <summary>
/// Explicit table: currency code → flag file name (without extension) in Assets/Flags.
/// Replaces the former "first two letters of the code" rule. Only fiat currencies tied to a
/// country or region have an entry; metals (XAU, XAG, XPT, XPD), cryptos and supranational
/// units without a flag (XDR, CMD) have none: callers get null and show an emoji or a neutral icon.
/// CFA/CFP francs and the East Caribbean dollar keep the historical "un" flag.
/// </summary>
internal static class CurrencyFlagTable
{
    private static readonly Dictionary<string, string> Flags = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AED"] = "ae", ["AFN"] = "af", ["ALL"] = "al", ["AMD"] = "am", ["ANG"] = "cw", ["AOA"] = "ao",
        ["ARS"] = "ar", ["AUD"] = "au", ["AWG"] = "aw", ["AZN"] = "az", ["BAM"] = "ba", ["BBD"] = "bb",
        ["BDT"] = "bd", ["BHD"] = "bh", ["BIF"] = "bi", ["BMD"] = "bm", ["BND"] = "bn", ["BOB"] = "bo",
        ["BRL"] = "br", ["BSD"] = "bs", ["BTN"] = "bt", ["BWP"] = "bw", ["BYN"] = "by", ["BZD"] = "bz",
        ["CAD"] = "ca", ["CDF"] = "cd", ["CHF"] = "ch", ["CLP"] = "cl", ["CNH"] = "cn", ["CNY"] = "cn",
        ["COP"] = "co", ["CRC"] = "cr", ["CUP"] = "cu", ["CVE"] = "cv", ["CZK"] = "cz", ["DJF"] = "dj",
        ["DKK"] = "dk", ["DOP"] = "do", ["DZD"] = "dz", ["EGP"] = "eg", ["ERN"] = "er", ["ETB"] = "et",
        ["EUR"] = "eu", ["FJD"] = "fj", ["FKP"] = "fk", ["GBP"] = "gb", ["GEL"] = "ge", ["GGP"] = "gg",
        ["GHS"] = "gh", ["GIP"] = "gi", ["GMD"] = "gm", ["GNF"] = "gn", ["GTQ"] = "gt", ["GYD"] = "gy",
        ["HKD"] = "hk", ["HNL"] = "hn", ["HTG"] = "ht", ["HUF"] = "hu", ["IDR"] = "id", ["ILS"] = "il",
        ["IMP"] = "im", ["INR"] = "in", ["IQD"] = "iq", ["IRR"] = "ir", ["ISK"] = "is", ["JEP"] = "je",
        ["JMD"] = "jm", ["JOD"] = "jo", ["JPY"] = "jp", ["KES"] = "ke", ["KGS"] = "kg", ["KHR"] = "kh",
        ["KMF"] = "km", ["KPW"] = "kp", ["KRW"] = "kr", ["KWD"] = "kw", ["KYD"] = "ky", ["KZT"] = "kz",
        ["LAK"] = "la", ["LBP"] = "lb", ["LKR"] = "lk", ["LRD"] = "lr", ["LSL"] = "ls", ["LYD"] = "ly",
        ["MAD"] = "ma", ["MDL"] = "md", ["MGA"] = "mg", ["MKD"] = "mk", ["MMK"] = "mm", ["MNT"] = "mn",
        ["MOP"] = "mo", ["MRU"] = "mr", ["MUR"] = "mu", ["MVR"] = "mv", ["MWK"] = "mw", ["MXN"] = "mx",
        ["MYR"] = "my", ["MZN"] = "mz", ["NAD"] = "na", ["NGN"] = "ng", ["NIO"] = "ni", ["NOK"] = "no",
        ["NPR"] = "np", ["NZD"] = "nz", ["OMR"] = "om", ["PAB"] = "pa", ["PEN"] = "pe", ["PGK"] = "pg",
        ["PHP"] = "ph", ["PKR"] = "pk", ["PLN"] = "pl", ["PYG"] = "py", ["QAR"] = "qa", ["RON"] = "ro",
        ["RSD"] = "rs", ["RUB"] = "ru", ["RWF"] = "rw", ["SAR"] = "sa", ["SBD"] = "sb", ["SCR"] = "sc",
        ["SDG"] = "sd", ["SEK"] = "se", ["SGD"] = "sg", ["SHP"] = "sh", ["SLE"] = "sl", ["SOS"] = "so",
        ["SRD"] = "sr", ["SSP"] = "ss", ["STN"] = "st", ["SVC"] = "sv", ["SYP"] = "sy", ["SZL"] = "sz",
        ["THB"] = "th", ["TJS"] = "tj", ["TMT"] = "tm", ["TND"] = "tn", ["TOP"] = "to", ["TRY"] = "tr",
        ["TTD"] = "tt", ["TWD"] = "tw", ["TZS"] = "tz", ["UAH"] = "ua", ["UGX"] = "ug", ["USD"] = "us",
        ["UYU"] = "uy", ["UZS"] = "uz", ["VES"] = "ve", ["VND"] = "vn", ["VUV"] = "vu", ["WST"] = "ws",
        ["XAF"] = "un", ["XCD"] = "un", ["XCG"] = "cw", ["XOF"] = "un", ["XPF"] = "un", ["YER"] = "ye",
        ["ZAR"] = "za", ["ZMW"] = "zm", ["ZWG"] = "zw",
    };

    /// <summary>Every code that has a flag, in uppercase (keys of the table, unordered).</summary>
    public static IEnumerable<string> Codes => Flags.Keys;

    /// <summary>Flag file name for <paramref name="code"/>, or null when the asset has no country flag.</summary>
    public static string? Get(string? code) =>
        code is not null && Flags.TryGetValue(code.Trim(), out var flag) ? flag : null;
}
