namespace xRate.Core.Currencies;

/// <summary>Simplified Chinese currency names for <see cref="CurrencyAliases"/> (written without spaces: "100美元换成欧元").</summary>
/// <remarks>
/// "元" and "块" alone are CNY (yuan, colloquial "kuai"). "比索", "法郎", "克朗", "第纳尔", "迪拉姆" and "里亚尔"
/// alone are ambiguous. "白金" is not mapped (platinum or white gold): platinum is "铂金" or XPT.
/// </remarks>
internal static class CurrencyNamesChinese
{
    public static readonly (string Code, string[] Names)[] Names =
    {
        ("USD", new[] { "美元", "美金", "美圆" }),
        ("EUR", new[] { "欧元" }),
        ("GBP", new[] { "英镑" }),
        ("JPY", new[] { "日元", "日圆" }),
        ("CHF", new[] { "瑞士法郎", "瑞郎" }),
        ("CAD", new[] { "加元", "加拿大元" }),
        ("AUD", new[] { "澳元", "澳大利亚元" }),
        ("NZD", new[] { "新西兰元", "纽元" }),
        ("HKD", new[] { "港元", "港币" }),
        ("SGD", new[] { "新加坡元", "新元" }),
        ("CNY", new[] { "人民币", "元", "块" }),
        ("TWD", new[] { "新台币", "台币" }),
        ("INR", new[] { "卢比", "印度卢比" }),
        ("RUB", new[] { "卢布", "俄罗斯卢布" }),
        ("KRW", new[] { "韩元", "韩币" }),
        ("MXN", new[] { "墨西哥比索" }),
        ("BRL", new[] { "雷亚尔", "巴西雷亚尔" }),
        ("TRY", new[] { "里拉", "土耳其里拉" }),
        ("ZAR", new[] { "兰特", "南非兰特" }),
        ("SEK", new[] { "瑞典克朗" }),
        ("NOK", new[] { "挪威克朗" }),
        ("DKK", new[] { "丹麦克朗" }),
        ("THB", new[] { "泰铢" }),
        ("PLN", new[] { "兹罗提", "波兰兹罗提" }),
        ("BTC", new[] { "比特币" }),
        ("ETH", new[] { "以太坊", "以太币" }),
        ("USDT", new[] { "泰达币" }),
        ("XAU", new[] { "黄金" }),
        ("XAG", new[] { "白银" }),
        ("XPT", new[] { "铂金" }),
    };

    /// <summary>Words naming several currencies in Chinese.</summary>
    public static readonly string[] Ambiguous = { "比索", "法郎", "克朗", "第纳尔", "迪拉姆", "里亚尔" };
}
