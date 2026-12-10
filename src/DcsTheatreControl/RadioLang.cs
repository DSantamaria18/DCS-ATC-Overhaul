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
    static List<(Regex Rx, string To)> inRules = new();
    static List<List<(Regex Rx, string To)>> outRules = new();   // passes in file order
    /// Coverage report: translated calls that still contain English words go once into this file (Root\idioma-sin-traducir.txt), to grow the tables from real flights.
    static string? missingFile;
    static readonly HashSet<string> missing = new();
    static readonly Regex EnglishLeft = new(@"\b(?:the|you|your|is|are|to|of|and|for|with|on|at|cleared|request|approved|runway|report|say|traffic|contact|turn|hold|taxi|wind|miles?|feet)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static readonly JsonDocumentOptions Opts = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
    const RegexOptions RxOpts = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    /// Loads the tables of a language; unknown language or missing tables = English (logged by the caller through the returned message).
    public static string? Load(string? code, string root)
    {
        code = string.IsNullOrWhiteSpace(code) ? "en" : code.Trim().ToLowerInvariant();
        Code = "en"; inRules = new(); outRules = new(); missingFile = null;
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
        missingFile = Path.Combine(root, "idioma-sin-traducir.txt");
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

    /// salida.jsonc: { "numeros": { "two": "dos", ... }, "frases": { "cleared to land": "autorizado a aterrizar", "wind (\\w+) at (\\w+)": "viento $1, $2" } }.
    /// Each object is a pass, in file order, so a later pass can capture what an earlier one produced (numbers already in Spanish).
    /// Top-level strings form one more pass at the end. Within a pass longer patterns first.
    internal static List<List<(Regex Rx, string To)>> ParseOut(string json)
    {
        using var d = JsonDocument.Parse(json, Opts);
        static List<(Regex, string)> Pass(IEnumerable<JsonProperty> ps) => ps.OrderByDescending(p => p.Name.Length)
            .Select(p => (new Regex($@"(?<![\p{{L}}\d]){p.Name}(?![\p{{L}}\d])", RxOpts), p.Value.GetString()!)).ToList();
        var all = d.RootElement.EnumerateObject().ToList();
        var passes = all.Where(p => p.Value.ValueKind == JsonValueKind.Object).Select(p => Pass(p.Value.EnumerateObject())).ToList();
        if (all.Any(p => p.Value.ValueKind == JsonValueKind.String)) passes.Add(Pass(all.Where(p => p.Value.ValueKind == JsonValueKind.String)));
        return passes;
    }

    /// Pilot's words (as transcribed) -> English for the engine. English words the pilot mixes in stay as they are.
    public static string In(string text) => Apply(inRules, text);

    /// Controller's English -> radio language. A phrase without a rule stays English (still understandable on the radio).
    /// A translated sentence starts with a capital again ("…approved. Runway" -> "…aprobada. pista" -> "…aprobada. Pista").
    public static string Out(string text)
    {
        var o = outRules.Aggregate(text, (t, pass) => Apply(pass, t));
        if (missingFile != null && EnglishLeft.IsMatch(o)) Missing(text, o);
        return o == text ? o : Regex.Replace(o, @"(^|[.!?] )(\p{Ll})", m => m.Groups[1].Value + char.ToUpperInvariant(m.Groups[2].Value[0]));
    }

    static void Missing(string en, string o)
    {
        lock (missing)
        {
            if (missing.Count >= 2000 || !missing.Add(en)) return;
            try { File.AppendAllText(missingFile!, $"{en}\n  -> {o}\n"); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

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
            Check(In("Enfield 1-1, listo para salir") == "Enfield 1-1, ready for departure" && In("listo en cabecera") == "ready for departure" && In("listos para despegue") == "ready for departure", "variantes -> ready for departure");
            Check(In("Enfield 1-1, request taxi") == "Enfield 1-1, request taxi", "el inglés se sigue entendiendo");
            Check(Out("Enfield one one, say again.") == "Enfield uno uno, repita.", "salida: say again -> " + Out("Enfield one one, say again."));
            // Torre y Rodadura (fase 1): frases reales del selftest de upstream, números en español, mayúscula tras el punto
            foreach (var (en, es) in new[]
            {
                ("Enfield one one, Kutaisi Ground, start up approved. Runway two five in use, wind calm, altimeter two niner niner two. Report ready to taxi.",
                 "Enfield uno uno, Control de tierra de Kutaisi, puesta en marcha autorizada. Pista dos cinco en servicio, viento en calma, altímetro dos nueve nueve dos. Notifique listo para rodar."),
                ("Enfield one one, Test Field Ground, taxi to holding point runway one three, wind calm, QNH one zero one three.",
                 "Enfield uno uno, Control de tierra de Test Field, ruede al punto de espera pista uno tres, viento en calma, QNH uno cero uno tres."),
                ("Enfield one one, hold short runway two five, wake turbulence, 2 minute interval.",
                 "Enfield uno uno, manténgase en punto de espera pista dos cinco, estela turbulenta, intervalo de 2 minutos."),
                ("Enfield one one, runway two five, line up and wait, traffic on the runway.",
                 "Enfield uno uno, pista dos cinco, ruede a posición y espere, tráfico en la pista."),
                ("Enfield one one, runway two five, wind calm, cleared for takeoff, left closed traffic approved, report base.",
                 "Enfield uno uno, pista dos cinco, viento en calma, autorizado a despegar, circuito cerrado por la izquierda autorizado, notifique base."),
                ("Enfield one one, wind two four zero at eight, cleared to land.",
                 "Enfield uno uno, viento dos cuatro cero grados, ocho nudos, autorizado a aterrizar."),
                ("Enfield one one, turn base, number 2, follow the C 130 on 1 mile final, report final.",
                 "Enfield uno uno, vire a base, número 2, siga al C 130 en final de 1 milla, notifique final."),
                ("Enfield one one, traffic 2 o'clock, 5 miles, eastbound, 1000 feet above, Viper.",
                 "Enfield uno uno, tráfico a las 2, 5 millas, rumbo este, 1000 pies por encima, Viper."),
                ("Enfield one one, Kutaisi Tower, you are entering the Kutaisi control zone without clearance, 3 miles north of the field, turn left heading three five zero, remain clear of the control zone.",
                 "Enfield uno uno, Torre de Kutaisi, está entrando en la zona de control de Kutaisi sin autorización, 3 millas al norte del campo, vire a la izquierda rumbo tres cinco cero, manténgase fuera de la zona de control."),
                ("Enfield one one, squawk four three two one, QNH one zero one three, contact Kutaisi Tower one three four decimal zero.",
                 "Enfield uno uno, transponda cuatro tres dos uno, QNH uno cero uno tres, contacte Torre de Kutaisi uno tres cuatro decimal cero."),
                ("Enfield one one, expedite vacating, traffic C 130 on 2 mile final, contact Kutaisi Ground two six four decimal five when vacated.",
                 "Enfield uno uno, abandone la pista sin demora, tráfico C 130 en final de 2 millas, contacte Control de tierra de Kutaisi dos seis cuatro decimal cinco cuando abandone la pista."),
                ("Enfield one one, radar service terminated, squawk VFR, frequency change approved. Goodbye.",
                 "Enfield uno uno, servicio radar terminado, transponda VFR, cambio de frecuencia autorizado. Adiós."),
            })
                Check(Out(en) == es, $"salida: {en} -> {Out(en)}");
            Check(Out("Unbekannte Phrase bleibt.") == "Unbekannte Phrase bleibt.", "sin regla no cambia");
            // own table under Root\lang\es wins over the embedded one
            Directory.CreateDirectory(Path.Combine(tmp, "lang", "es"));
            File.WriteAllText(Path.Combine(tmp, "lang", "es", "entrada.jsonc"), "{ // propia\n \"request taxi\": [\"quiero rodar\"], }");
            Check(Load("es", tmp) == null && In("quiero rodar") == "request taxi" && In("solicito rodaje") == "solicito rodaje", "la tabla propia gana");
            // a broken table: English radio, message for the log
            File.WriteAllText(Path.Combine(tmp, "lang", "es", "entrada.jsonc"), "{ \"request taxi\": [\"(\"] }");
            Check(Load("es", tmp) is { } msg && msg.Contains("no válida") && Code == "en" && Out("say again") == "say again", "tabla rota -> inglés");
            // coverage report: an untranslated call lands once in idioma-sin-traducir.txt
            File.Delete(Path.Combine(tmp, "lang", "es", "entrada.jsonc"));   // the broken table from above
            Check(Load("es", tmp) == null, "es otra vez");
            Out("Enfield one one, the banana is ripe."); Out("Enfield one one, the banana is ripe."); Out("Enfield one one, roger.");
            var rep = File.ReadAllText(Path.Combine(tmp, "idioma-sin-traducir.txt"));
            Check(rep.Split("banana").Length == 3 && !rep.Contains("roger"), "informe de cobertura: " + rep);
            Check(Load("xx", tmp) is { } m2 && m2.Contains("sin tablas") && Code == "en", "idioma desconocido -> inglés");
        }
        finally { Load("en", tmp); try { Directory.Delete(tmp, true); } catch (IOException) { } }
        Console.WriteLine("OK   Idioma: en neutro, variantes es, salida de Torre/Rodadura en español, tabla propia, vuelta al inglés");
    }
}
