using System.Text.Json;
using System.Text.RegularExpressions;

namespace DcsTheatreControl;

/// Fork (DCS-ATC-Overhaul): radio language at the edges. The engine keeps speaking and understanding English; this class only
/// translates at the two places every call passes through:
/// - In():  what Whisper heard -> the English the engine expects (Program.Transcribe). Many variants per canonical English phrase.
/// - Out(): what a controller says -> the radio language (Program.SpeakOne, before text and voice).
/// Tables: lang/&lt;code&gt;/entrada.jsonc and salida.jsonc, embedded in the exe; a file of the same name under Root\lang\&lt;code&gt;\ wins (own edits).
/// "en" (default) changes nothing, so upstream behaviour and its tests stay as they are.
static class RadioLang
{
    /// Radio language code ("en", "es"); set from Config.RadioLanguage by Load.
    public static string Code { get; private set; } = "en";
    static List<(Regex Rx, string To)> inRules = new(), outRules = new();

    static readonly JsonDocumentOptions Opts = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
    const RegexOptions RxOpts = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    /// Loads the tables of a language; unknown language or missing tables = English (logged by the caller through the returned message).
    public static string? Load(string? code, string root)
    {
        code = string.IsNullOrWhiteSpace(code) ? "en" : code.Trim().ToLowerInvariant();
        Code = "en"; inRules = new(); outRules = new();
        if (code == "en") return null;
        var entrada = Read(code, "entrada.jsonc", root);
        var salida = Read(code, "salida.jsonc", root);
        if (entrada == null && salida == null) return $"[Idioma] '{code}' sin tablas (lang/{code}/entrada.jsonc, salida.jsonc): radio en inglés.";
        try
        {
            inRules = ParseIn(entrada ?? "{}");
            outRules = ParseOut(salida ?? "{}");
        }
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidOperationException)
        {
            inRules = new(); outRules = new();
            return $"[Idioma] Tabla de '{code}' no válida ({e.Message}): radio en inglés.";
        }
        Code = code;
        return null;
    }

    static string? Read(string code, string file, string root)
    {
        var own = Path.Combine(root, "lang", code, file);
        if (File.Exists(own)) return File.ReadAllText(own);
        using var s = typeof(RadioLang).Assembly.GetManifestResourceStream($"lang-{code}-{file}");
        return s == null ? null : new StreamReader(s).ReadToEnd();
    }

    /// entrada.jsonc: { "request taxi": ["solicito rodaje", "pido rodaje"], ... }. Variants are regex (word-bounded, case-insensitive);
    /// longer variants are tried first, so "solicito rodaje" wins over a shorter "rodaje".
    internal static List<(Regex, string)> ParseIn(string json)
    {
        using var d = JsonDocument.Parse(json, Opts);
        return d.RootElement.EnumerateObject()
            .SelectMany(p => (p.Value.ValueKind == JsonValueKind.Array ? p.Value.EnumerateArray().Select(v => v.GetString()!) : new[] { p.Value.GetString()! })
                .Select(v => (Var: v, To: p.Name)))
            .OrderByDescending(x => x.Var.Length)
            .Select(x => (new Regex($@"(?<![\p{{L}}\d]){x.Var}(?![\p{{L}}\d])", RxOpts), x.To)).ToList();
    }

    /// salida.jsonc: { "cleared to land": "autorizado a aterrizar", "runway (\\w+)": "pista $1", ... }; longer patterns first.
    internal static List<(Regex, string)> ParseOut(string json)
    {
        using var d = JsonDocument.Parse(json, Opts);
        return d.RootElement.EnumerateObject().OrderByDescending(p => p.Name.Length)
            .Select(p => (new Regex($@"(?<![\p{{L}}\d]){p.Name}(?![\p{{L}}\d])", RxOpts), p.Value.GetString()!)).ToList();
    }

    /// Pilot's words (as transcribed) -> English for the engine. English words the pilot mixes in stay as they are.
    public static string In(string text) => Apply(inRules, text);

    /// Controller's English -> radio language. A phrase without a rule stays English (still understandable on the radio).
    public static string Out(string text) => Apply(outRules, text);

    /// One pass per rule, but a rule never rewrites what an earlier rule produced (a mark stands in for it until the end). At most 6400 hits per call.
    static string Apply(List<(Regex Rx, string To)> rules, string text)
    {
        if (rules.Count == 0 || string.IsNullOrEmpty(text)) return text;
        var done = new List<string>();
        foreach (var (rx, to) in rules)
            text = rx.Replace(text, m => { done.Add(m.Result(to)); return ((char)(0xE000 + done.Count - 1)).ToString(); });   // private-use char: no rule matches it
        return Regex.Replace(text, "[\uE000-\uF8FF]", m => done[m.Value[0] - 0xE000]);
    }

    /// --selftest: English changes nothing, Spanish variants reach the same English phrase, own tables win, bad tables fall back to English.
    internal static void SelfTest()
    {
        void Check(bool ok, string what) { if (!ok) throw new Exception("Idioma: " + what); }
        var tmp = Directory.CreateTempSubdirectory("DcsTheatreControl-Lang-").FullName;
        try
        {
            Check(Load("en", tmp) == null && Code == "en" && In("solicito rodaje") == "solicito rodaje" && Out("cleared to land") == "cleared to land", "en no cambia nada");
            Check(Load("es", tmp) == null && Code == "es", "tablas es incluidas en el exe");
            Check(In("Enfield 1-1, solicito rodaje") == "Enfield 1-1, request taxi" && In("Enfield 1-1, pido rodaje") == "Enfield 1-1, request taxi", "variantes -> request taxi: " + In("Enfield 1-1, pido rodaje"));
            Check(In("Enfield 1-1, listo para salir") == "Enfield 1-1, ready for departure" && In("listo en cabecera") == "ready for departure", "variantes -> ready for departure");
            Check(In("Enfield 1-1, request taxi") == "Enfield 1-1, request taxi", "el inglés se sigue entendiendo");
            Check(Out("Enfield one one, cleared to land runway two five.") == "Enfield one one, autorizado a aterrizar pista two five.", "salida: " + Out("Enfield one one, cleared to land runway two five."));
            Check(Out("Enfield one one, say again.") == "Enfield one one, repita.", "salida: say again");
            Check(Out("Unbekannte Phrase bleibt.") == "Unbekannte Phrase bleibt.", "sin regla no cambia");
            // own table under Root\lang\es wins over the embedded one
            Directory.CreateDirectory(Path.Combine(tmp, "lang", "es"));
            File.WriteAllText(Path.Combine(tmp, "lang", "es", "entrada.jsonc"), "{ // propia\n \"request taxi\": [\"quiero rodar\"], }");
            Check(Load("es", tmp) == null && In("quiero rodar") == "request taxi" && In("solicito rodaje") == "solicito rodaje", "la tabla propia gana");
            // a broken table: English radio, message for the log
            File.WriteAllText(Path.Combine(tmp, "lang", "es", "entrada.jsonc"), "{ \"request taxi\": [\"(\"] }");
            Check(Load("es", tmp) is { } msg && msg.Contains("no válida") && Code == "en" && Out("say again") == "say again", "tabla rota -> inglés");
            Check(Load("xx", tmp) is { } m2 && m2.Contains("sin tablas") && Code == "en", "idioma desconocido -> inglés");
        }
        finally { Load("en", tmp); try { Directory.Delete(tmp, true); } catch (IOException) { } }
        Console.WriteLine("OK   Idioma: en neutro, variantes es, tabla propia, vuelta al inglés");
    }
}
