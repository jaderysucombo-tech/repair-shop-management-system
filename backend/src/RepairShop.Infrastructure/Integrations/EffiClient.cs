using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using RepairShop.Application.Abstractions;

namespace RepairShop.Infrastructure.Integrations;

/// <summary>
/// Effi ERP REST client. GET api/{recurso}?filtros&amp;pagina&amp;por_pagina lists records
/// (response: { data: [...], paginacion: {...} }), POST api/{recurso} creates a document.
/// Effi returns most numbers as strings, so parsing here is deliberately lenient.
/// </summary>
public sealed class EffiClient : IEffiClient
{
    public const string HttpClientName = "effi";

    private readonly IHttpClientFactory _http;
    private readonly IMemoryCache _cache;
    private readonly string? _apiKey;

    public EffiClient(IHttpClientFactory http, IMemoryCache cache, IConfiguration config)
    {
        _http = http;
        _cache = cache;
        _apiKey = config["Integrations:Effi:ApiKey"];
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_apiKey);

    public async Task<IReadOnlyList<EffiArticle>> SearchArticlesAsync(string query, int max, CancellationToken ct)
    {
        var q = query.Trim();
        var take = Math.Clamp(max, 1, 100);
        var found = new Dictionary<int, EffiArticle>();

        // Exact barcode / reference prefix first (a scanned or typed code), then keywords in the name.
        if (!q.Contains(' '))
        {
            foreach (var a in await ListArticlesAsync(new() { ["referencia"] = q + "%", ["ventas"] = "1" }, take, ct)) found.TryAdd(a.Id, a);
            if (found.Count == 0 && q.All(char.IsDigit))
                foreach (var a in await ListArticlesAsync(new() { ["c_barras"] = q }, take, ct)) found.TryAdd(a.Id, a);
        }
        if (found.Count < take)
            foreach (var a in await ListArticlesAsync(new() { ["descripcion"] = q, ["ventas"] = "1" }, take, ct)) found.TryAdd(a.Id, a);

        return found.Values.Take(take).ToList();
    }

    public async Task<EffiArticle?> GetArticleAsync(int id, CancellationToken ct)
        => (await ListArticlesAsync(new() { ["id"] = id.ToString(CultureInfo.InvariantCulture) }, 1, ct)).FirstOrDefault();

    public async Task<IReadOnlyList<EffiCustomer>> SearchCustomersAsync(EffiCustomerQuery query, int max, CancellationToken ct)
    {
        var filters = new Dictionary<string, string>();
        if (query.Code is int code) filters["codigo"] = code.ToString(CultureInfo.InvariantCulture);
        if (!string.IsNullOrWhiteSpace(query.Number)) filters["numero"] = query.Number.Trim();
        if (!string.IsNullOrWhiteSpace(query.Name)) filters["nombre"] = query.Name.Trim();
        if (!string.IsNullOrWhiteSpace(query.Phone)) filters["celular"] = query.Phone.Trim();
        if (filters.Count == 0) return Array.Empty<EffiCustomer>();

        var rows = await ListAsync("cliente", filters, Math.Clamp(max, 1, 100), ct);
        return rows.Select(ParseCustomer).Where(c => c is not null).Select(c => c!).ToList();
    }

    public Task<IReadOnlyList<EffiTax>> GetTaxesAsync(CancellationToken ct)
        => _cache.GetOrCreateAsync("effi:taxes", async e =>
        {
            e.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30);
            var rows = await ListAsync("impuesto", new(), 100, ct);
            IReadOnlyList<EffiTax> taxes = rows
                .Select(r => new EffiTax(
                    Int(r, "id") ?? 0,
                    Str(r, "nombre") ?? "",
                    Str(r, "t_calculo") != "2",
                    Dec(r, "valor") ?? 0m))
                .Where(t => t.Id > 0)
                .ToList();
            return taxes;
        })!;

    public async Task<EffiCreatedDocument> CreateRemissionAsync(EffiRemissionRequest r, CancellationToken ct)
    {
        var lines = r.Lines;
        var total = 0m;
        var taxes = (await GetTaxesAsync(ct)).ToDictionary(t => t.Id);
        var impuestos = new JsonObject();
        for (var i = 0; i < lines.Count; i++)
        {
            var subtotal = decimal.Round(lines[i].UnitPrice * lines[i].Quantity, 2, MidpointRounding.AwayFromZero);
            total += subtotal;
            if (lines[i].TaxIds.Count == 0) continue;
            impuestos[(i + 1).ToString(CultureInfo.InvariantCulture)] = new JsonArray(lines[i].TaxIds.Select(t => (JsonNode)t).ToArray());
            foreach (var t in lines[i].TaxIds)
                if (taxes.TryGetValue(t, out var tax)) total += tax.Compute(subtotal, lines[i].Quantity);
        }

        var body = new JsonObject
        {
            ["idempotency_key"] = r.IdempotencyKey,
            ["action"] = 1,
            ["sucursal"] = r.Sucursal,
            ["bodega"] = r.Bodega,
            ["centro_costos"] = r.CentroCostos,
            ["fecha_entrega"] = r.DeliveryDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["divisa"] = "COP",
            ["trm"] = 1,
            ["cliente"] = r.ClientCode,
            ["observacion"] = r.Observation,
            ["articulo"] = new JsonArray(lines.Select(l => (JsonNode)l.ArticleId).ToArray()),
            ["descripcion"] = new JsonArray(lines.Select(l => (JsonNode)l.Description).ToArray()),
            ["cantidad"] = new JsonArray(lines.Select(l => (JsonNode)l.Quantity).ToArray()),
            ["precio"] = new JsonArray(lines.Select(l => (JsonNode)l.UnitPrice).ToArray()),
            ["descuento"] = new JsonArray(lines.Select(_ => (JsonNode)0).ToArray()),
            ["observacion_concepto"] = new JsonArray(lines.Select(l => (JsonNode?)l.Note).ToArray()),
            ["impuestos"] = impuestos,
            ["t_forma_pago"] = new JsonArray(r.FormaPago),
            ["valor_forma_pago"] = new JsonArray(total)
        };
        if (r.Vendedor is int vendedor) body["vendedor"] = vendedor;
        if (r.MedioPago is int medio)
        {
            body["medio_pago"] = new JsonArray(medio);
            body["sucursal_caja_medio_pago"] = new JsonArray(r.CajaSucursal);
            body["id_caja_medio_pago"] = new JsonArray(r.CajaId);
            body["valor_medio_pago"] = new JsonArray(total);
        }

        var client = CreateClient();
        using var req = new HttpRequestMessage(HttpMethod.Post, "remision_v")
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")
        };
        using var res = await Send(client, req, ct);
        var text = await res.Content.ReadAsStringAsync(ct);

        if (res.StatusCode == HttpStatusCode.Conflict)
            return new EffiCreatedDocument(FindId(text), null, true, Truncate(text));
        if (!res.IsSuccessStatusCode)
            throw new EffiApiException(ExtractError(text) ?? $"Effi rechazó la remisión (HTTP {(int)res.StatusCode}).", (int)res.StatusCode);

        return new EffiCreatedDocument(FindId(text), FindTotal(text), false, Truncate(text));
    }

    // ===== Internals =====

    private async Task<IReadOnlyList<EffiArticle>> ListArticlesAsync(Dictionary<string, string> filters, int take, CancellationToken ct)
        => (await ListAsync("articulo", filters, take, ct)).Select(ParseArticle).Where(a => a is not null).Select(a => a!).ToList();

    private async Task<List<JsonObject>> ListAsync(string resource, Dictionary<string, string> filters, int perPage, CancellationToken ct)
    {
        var client = CreateClient();
        var qs = string.Join('&', filters
            .Append(new KeyValuePair<string, string>("pagina", "1"))
            .Append(new KeyValuePair<string, string>("por_pagina", perPage.ToString(CultureInfo.InvariantCulture)))
            .Select(kv => $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value)}"));

        using var req = new HttpRequestMessage(HttpMethod.Get, $"{resource}?{qs}");
        using var res = await Send(client, req, ct);
        var text = await res.Content.ReadAsStringAsync(ct);
        if (!res.IsSuccessStatusCode)
            throw new EffiApiException(ExtractError(text) ?? $"Effi respondió HTTP {(int)res.StatusCode} al consultar {resource}.", (int)res.StatusCode);

        var node = ParseJson(text);
        var data = node switch
        {
            JsonObject o when o["data"] is JsonArray a => a,
            JsonArray a => a,
            _ => null
        };
        return data?.OfType<JsonObject>().ToList() ?? new List<JsonObject>();
    }

    private HttpClient CreateClient()
    {
        if (!IsConfigured) throw new EffiApiException("La integración con Effi no está configurada (falta la API key).");
        var client = _http.CreateClient(HttpClientName);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        return client;
    }

    private static async Task<HttpResponseMessage> Send(HttpClient client, HttpRequestMessage req, CancellationToken ct)
    {
        try
        {
            return await client.SendAsync(req, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            throw new EffiApiException("No fue posible conectarse con Effi. Intente de nuevo en unos minutos.", null, ex);
        }
    }

    internal static EffiArticle? ParseArticle(JsonObject r)
    {
        var id = Int(r, "id");
        if (id is null or <= 0) return null;

        var prices = Arr(r, "lista_precios_venta", "precios_venta")
            .Select(p => new EffiPrice(Int(p, "tarifa_precio"), Str(p, "nombre_tarifa_precio"), Dec(p, "precio") ?? 0m))
            .ToList();
        var taxIds = Arr(r, "lista_impuesto", "lista_impuestos", "impuesto")
            .Select(t => Int(t, "impuesto") ?? Int(t, "id") ?? 0)
            .Where(t => t > 0)
            .Distinct()
            .ToList();
        var stock = Arr(r, "lista_stock_bodegas", "stock_bodegas")
            .Select(s => new EffiWarehouseStock(Int(s, "sucursal") ?? 0, Str(s, "nombre_sucursal"), Int(s, "bodega") ?? 0, Str(s, "nombre_bodega"), Dec(s, "stock") ?? 0m))
            .ToList();
        var gestion = Int(r, "gestion_stock") ?? 0;

        return new EffiArticle(
            id.Value,
            Str(r, "referencia"),
            Str(r, "descripcion") ?? Str(r, "nombre") ?? $"Artículo {id}",
            Str(r, "nombre_marca"),
            Str(r, "nombre_categoria"),
            gestion >= 2,
            prices,
            taxIds,
            stock);
    }

    internal static EffiCustomer? ParseCustomer(JsonObject r)
    {
        var code = Int(r, "tercero") ?? Int(r, "codigo");
        if (code is null or <= 0) return null;
        return new EffiCustomer(
            code.Value,
            Str(r, "id") ?? Str(r, "numero"),
            Str(r, "nombre") ?? Str(r, "razon_social") ?? $"Cliente {code}",
            Str(r, "celular") ?? Str(r, "whatsapp") ?? Str(r, "telefono_1"),
            Str(r, "email") ?? Str(r, "correo"));
    }

    private static IEnumerable<JsonObject> Arr(JsonObject r, params string[] names)
    {
        foreach (var n in names)
            if (r[n] is JsonArray a)
                return a.OfType<JsonObject>();
        return Array.Empty<JsonObject>();
    }

    private static string? Str(JsonObject r, string name)
    {
        var v = r[name];
        if (v is null) return null;
        var s = v is JsonValue jv && jv.TryGetValue<string>(out var str) ? str : v.ToJsonString();
        return string.IsNullOrWhiteSpace(s) ? null : s.Trim();
    }

    private static int? Int(JsonObject r, string name)
        => Dec(r, name) is decimal d && d == decimal.Truncate(d) && d is >= int.MinValue and <= int.MaxValue ? (int)d : null;

    private static decimal? Dec(JsonObject r, string name)
    {
        var v = r[name];
        if (v is not JsonValue jv) return null;
        if (jv.TryGetValue<decimal>(out var d)) return d;
        if (jv.TryGetValue<string>(out var s) && decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)) return parsed;
        return null;
    }

    private static JsonNode? ParseJson(string text)
    {
        try { return JsonNode.Parse(text); }
        catch (JsonException) { return null; }
    }

    /// <summary>Finds the created document id in Effi's answer, whatever its exact shape.</summary>
    internal static string? FindId(string text)
    {
        var node = ParseJson(text);
        foreach (var o in Candidates(node))
            foreach (var key in new[] { "id", "id_remision", "id_transaccion", "numero" })
                if (Str(o, key) is string s) return s;
        return null;
    }

    private static decimal? FindTotal(string text)
    {
        var node = ParseJson(text);
        foreach (var o in Candidates(node))
            foreach (var key in new[] { "total_transaccion", "total" })
                if (Dec(o, key) is decimal d) return d;
        return null;
    }

    private static IEnumerable<JsonObject> Candidates(JsonNode? node)
    {
        if (node is not JsonObject o) yield break;
        foreach (var key in new[] { "data", "transaccion", "remision" })
        {
            if (o[key] is JsonObject inner) yield return inner;
            if (o[key] is JsonArray arr && arr.FirstOrDefault() is JsonObject first) yield return first;
        }
        yield return o;
    }

    internal static string? ExtractError(string text)
    {
        var node = ParseJson(text);
        if (node is JsonObject o)
        {
            foreach (var key in new[] { "mensaje", "message", "error", "errores", "errors", "detail" })
            {
                var v = o[key];
                if (v is null) continue;
                var s = v is JsonValue jv && jv.TryGetValue<string>(out var str) ? str : v.ToJsonString();
                if (!string.IsNullOrWhiteSpace(s)) return Truncate(s, 500);
            }
        }
        return string.IsNullOrWhiteSpace(text) ? null : Truncate(text, 300);
    }

    private static string Truncate(string s, int max = 2000) => s.Length > max ? s[..max] : s;
}
