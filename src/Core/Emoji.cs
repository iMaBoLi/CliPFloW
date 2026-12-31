namespace ClipFlow.Core;

/// <summary>Built-in emoji and symbols with English search words.</summary>
public static class Emoji
{
    public sealed record Entry(string Symbol, string Name);

    private const string Data =
        "😀:grinning smile smileys|😂:joy laugh tears smileys|🤣:rofl laugh smileys|😊:blush happy smileys|😍:love eyes smileys|😘:kiss smileys|" +
        "😎:cool sunglasses smileys|🤔:thinking smileys|😅:sweat smile smileys|😭:cry sob smileys|😢:sad tear smileys|😡:angry mad smileys|" +
        "😱:scream shock smileys|😴:sleep smileys|🥳:party celebrate smileys|😇:angel smileys|🙄:eye roll smileys|😉:wink smileys|" +
        "🙂:smile smileys|🙃:upside down smileys|😋:yum smileys|🤗:hug smileys|🤩:star eyes wow smileys|🥺:pleading smileys|" +
        "😬:grimace smileys|🤯:mind blown smileys|🤮:sick smileys|🤒:ill fever smileys|😏:smirk smileys|😐:neutral smileys|" +
        "👍:thumbs up yes like hands|👎:thumbs down no hands|👌:ok hands|✌️:victory peace hands|🤞:fingers crossed luck hands|👏:clap hands|" +
        "🙌:hooray hands|🙏:pray thanks please hands|💪:strong muscle hands|👋:wave hello bye hands|🤝:handshake deal hands|👉:point right hands|" +
        "👈:point left hands|👆:point up hands|👇:point down hands|✍️:write hands|🫡:salute hands|🤟:love you hands|" +
        "❤️:red heart love hearts|🧡:orange heart hearts|💛:yellow heart hearts|💚:green heart hearts|💙:blue heart hearts|💜:purple heart hearts|" +
        "🖤:black heart hearts|🤍:white heart hearts|💔:broken heart hearts|💕:two hearts hearts|💯:hundred hearts|✨:sparkles hearts|" +
        "⭐:star hearts|🌟:glowing star hearts|🔥:fire hot hearts|💥:boom hearts|🎉:tada party hearts|🎊:confetti hearts|" +
        "🎁:gift hearts|🏆:trophy win hearts|📌:pin objects|📎:paperclip objects|📋:clipboard objects|📁:folder objects|" +
        "📄:document page objects|📅:calendar date objects|📈:chart up objects|📉:chart down objects|💡:idea bulb objects|🔒:lock objects|" +
        "🔑:key objects|⚙️:gear settings objects|🛠️:tools objects|💻:laptop computer objects|📱:phone mobile objects|📧:email mail objects|" +
        "🔗:link objects|✏️:pencil edit objects|🗑️:trash delete objects|⏰:alarm clock time objects|💰:money objects|🚀:rocket launch objects|" +
        "🐛:bug objects|☕:coffee objects|🍕:pizza objects|🎵:music objects|📷:camera objects|🌍:world earth objects|" +
        "☀️:sun objects|🌙:moon objects|🌧️:rain objects|❄️:snow objects|🌹:rose flower objects|🐱:cat objects|" +
        "🐶:dog objects|✅:check done marks|❌:cross wrong marks|⚠️:warning marks|❓:question marks|❗:exclamation marks|" +
        "➕:plus marks|➖:minus marks|🔴:red circle marks|🟢:green circle marks|🔵:blue circle marks|→:arrow right symbols|" +
        "←:arrow left symbols|↑:arrow up symbols|↓:arrow down symbols|↔:arrow both symbols|⇒:arrow implies symbols|✓:check tick symbols|" +
        "✗:cross symbols|•:bullet symbols|·:middle dot symbols|…:ellipsis symbols|—:em dash symbols|–:en dash symbols|" +
        "«:quote left guillemet symbols|»:quote right guillemet symbols|“:quote open symbols|”:quote close symbols|©:copyright symbols|®:registered symbols|" +
        "™:trademark symbols|°:degree symbols|±:plus minus symbols|×:times multiply symbols|÷:divide symbols|≈:approximately symbols|" +
        "≠:not equal symbols|≤:less or equal symbols|≥:greater or equal symbols|∞:infinity symbols|√:square root symbols|∑:sum symbols|" +
        "π:pi symbols|Δ:delta symbols|µ:micro symbols|€:euro symbols|£:pound symbols|¥:yen symbols|" +
        "$:dollar symbols|﷼:rial symbols|₿:bitcoin symbols|§:section symbols|¶:paragraph symbols|№:number symbols|" +
        "‰:per mille symbols|½:half symbols|¼:quarter symbols|★:black star symbols|☆:white star symbols|♥:heart suit symbols|" +
        "♪:note symbols";

    private static readonly Entry[] All = Data.Split('|').Select(p => new Entry(p.Substring(0, p.IndexOf(':')), p.Substring(p.IndexOf(':') + 1))).ToArray();

    public static List<Entry> Search(string query)
    {
        var words = query.Trim().ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        return All.Where(e => words.All(w => e.Name.Contains(w))).ToList();
    }
}
