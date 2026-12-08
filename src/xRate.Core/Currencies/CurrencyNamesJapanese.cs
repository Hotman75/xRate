namespace xRate.Core.Currencies;

/// <summary>Japanese currency names for <see cref="CurrencyAliases"/> (written without spaces: "100ドル", "1万円").</summary>
/// <remarks>
/// "ドル" alone is USD (as "dollar"). "金" and "銀" are not mapped (they also mean money and are parts of many
/// words): gold is "ゴールド" or XAU. "ペソ", "フラン", "クローナ", "クローネ", "ディナール", "ディルハム",
/// "リヤル" and "リアル" alone are ambiguous.
/// </remarks>
internal static class CurrencyNamesJapanese
{
    public static readonly (string Code, string[] Names)[] Names =
    {
        ("USD", new[] { "ドル", "米ドル", "アメリカドル", "usドル" }),
        ("EUR", new[] { "ユーロ" }),
        ("GBP", new[] { "ポンド", "英ポンド", "イギリスポンド" }),
        ("JPY", new[] { "円", "日本円" }),
        ("CHF", new[] { "スイスフラン" }),
        ("CAD", new[] { "カナダドル" }),
        ("AUD", new[] { "豪ドル", "オーストラリアドル" }),
        ("NZD", new[] { "ニュージーランドドル", "nzドル" }),
        ("HKD", new[] { "香港ドル" }),
        ("SGD", new[] { "シンガポールドル" }),
        ("CNY", new[] { "人民元", "中国元" }),
        ("INR", new[] { "ルピー", "インドルピー" }),
        ("RUB", new[] { "ルーブル", "ロシアルーブル" }),
        ("KRW", new[] { "ウォン", "韓国ウォン" }),
        ("MXN", new[] { "メキシコペソ" }),
        ("BRL", new[] { "レアル", "ブラジルレアル" }),
        ("TRY", new[] { "リラ", "トルコリラ" }),
        ("ZAR", new[] { "ランド", "南アフリカランド" }),
        ("SEK", new[] { "スウェーデンクローナ" }),
        ("NOK", new[] { "ノルウェークローネ" }),
        ("DKK", new[] { "デンマーククローネ" }),
        ("THB", new[] { "バーツ", "タイバーツ" }),
        ("BTC", new[] { "ビットコイン" }),
        ("ETH", new[] { "イーサリアム" }),
        ("XAU", new[] { "ゴールド" }),
        ("XAG", new[] { "シルバー" }),
        ("XPT", new[] { "プラチナ" }),
    };

    /// <summary>Words naming several currencies in Japanese.</summary>
    public static readonly string[] Ambiguous = { "ペソ", "フラン", "クローナ", "クローネ", "ディナール", "ディルハム", "リヤル", "リアル" };
}
