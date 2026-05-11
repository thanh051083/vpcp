using VPCP.Web.Models;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using MiniSoftware;
using Microsoft.Extensions.Logging;
using System.Text.RegularExpressions;

namespace VPCP.Web.Services;

public class DocxExportService : IDocxExportService
{
    private readonly ILogger<DocxExportService> _logger;

    public DocxExportService(ILogger<DocxExportService> logger)
    {
        _logger = logger;
    }

    public async Task<string> RenderAsync(PhieuXuatDetailsViewModel vm, string templatePath, string outputPath)
    {
        if (!File.Exists(templatePath))
            throw new FileNotFoundException($"Template not found: {templatePath}");

        var dir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        // Pre-process: copy template and merge split placeholder runs
        var normalizedPath = outputPath + ".normalized.docx";
        try
        {
            File.Copy(templatePath, normalizedPath, overwrite: true);
            MergeSplitRuns(normalizedPath);
            ExpandHorizontalGateTable(normalizedPath, vm.GateTotals ?? new List<GateTotalViewModel>());

            var value = BuildValueDictionary(vm);
            MiniWord.SaveAsByTemplate(outputPath, normalizedPath, value);
        }
        finally
        {
            if (File.Exists(normalizedPath))
                File.Delete(normalizedPath);
        }

        _logger.LogInformation("DocxExportService: rendered {Output} from {Template}", outputPath, templatePath);
        return await Task.FromResult(outputPath);
    }

    // ── Value dictionary ────────────────────────────────────────────────────

    private static Dictionary<string, object> BuildValueDictionary(PhieuXuatDetailsViewModel vm)
    {
        var gates = vm.GateTotals ?? new List<GateTotalViewModel>();
        var dict = new Dictionary<string, object>
        {
            ["ma_phieu"]          = vm.STTLSTRON.ToString(),
            ["ten_khach_hang"]    = vm.TENKHACHHANG ?? "",
            ["ten_du_an"]         = vm.TENDUAN ?? "",
            ["dia_diem_xd"]       = vm.DIADIEMXD ?? "",
            ["ten_hang_muc"]      = vm.TENHANGMUC ?? "",
            ["dia_chi"]           = vm.DIACHI ?? "",
            ["ma_dat_hang"]       = vm.MADATHANG?.ToString() ?? "",
            ["ngay_dat_hang"]     = vm.NGAYDATHANG?.ToString("dd/MM/yyyy") ?? "",
            ["bien_so"]           = vm.BIENSO ?? "",
            ["ten_lai_xe"]        = vm.TENLAIXE ?? "",
            ["ten_van_hanh"]      = vm.USERNAME ?? "",
            ["ngay_tron"]         = vm.NGAYTRON?.ToString("dd/MM/yyyy") ?? "",
            ["gio_bat_dau"]       = vm.GIOBATDAU?.ToString("HH:mm") ?? "",
            ["gio_xong"]          = vm.GIOXONG?.ToString("HH:mm") ?? "",
            ["ma_lstron"]         = vm.MALSTRON.ToString(),
            ["so_phieu"]          = vm.SOPHIEU?.ToString() ?? "",
            ["ten_mac_be_tong"]   = vm.TENMACBETONG ?? "",
            ["cuong_do"]          = vm.CUONGDO?.ToString() ?? "",
            ["cot_lieu_max"]      = vm.COTLIEUMAX?.ToString() ?? "",
            ["do_sut"]            = vm.DOSUT ?? "",
            ["met_khoi_dat_hang"] = vm.METKHOIDATHANG?.ToString("N2") ?? "",
            ["met_khoi_tich_luy"] = vm.METKHOITICHLUY?.ToString("N2") ?? "",
            ["tong_so_phieu"]     = vm.TONGSOPHIEU?.ToString() ?? "",
            ["ten_tram"]          = vm.TENTRAM ?? "",
            ["ten_phu_gia"]       = vm.TenPhuGia ?? "",

            // Collection tables — row dict keys must be field name ONLY (no collection prefix)
            ["DanhSachCua"] = gates
                .Select(g => new Dictionary<string, object>
                {
                    ["ten_cua"]         = g.TENCUAVL ?? "",
                    ["so_luong_thucte"] = g.SOLUONGTHUCTE?.ToString("N2") ?? ""
                }).ToList<object>(),

            ["DanhSachMe"] = (vm.Batches ?? new List<BatchDetailViewModel>())
                .Select(b => new Dictionary<string, object>
                {
                    ["stt_me_tron"] = b.SOTTMETRON?.ToString() ?? "",
                    ["m3_me_tron"]  = b.M3METRON?.ToString("N2") ?? ""
                }).ToList<object>()
        };

        // Individual gate keys: {{cua_1}}, {{cua_1_ten}}, ..., {{cua_N}}
        // Returns "" for indices beyond actual gate count (up to max 30)
        const int MaxGates = 30;
        for (int i = 1; i <= MaxGates; i++)
        {
            var gate = i <= gates.Count ? gates[i - 1] : null;
            dict[$"cua_{i}"]     = gate?.SOLUONGTHUCTE?.ToString("N2") ?? "";
            dict[$"cua_{i}_ten"] = gate?.TENCUAVL ?? "";
        }

        return dict;
    }

    // ── Horizontal gate table builder ───────────────────────────────────────

    private const string HorizontalGateMarker = "{{bang_cua_ngang}}";

    /// <summary>
    /// Finds the {{bang_cua_ngang}} marker paragraph and replaces it with a
    /// transposed table: header row = gate names, data row = quantities.
    /// MiniWord cannot do horizontal/column expansion, so we build it with OpenXml first.
    /// </summary>
    private void ExpandHorizontalGateTable(string docxPath, List<GateTotalViewModel> gates)
    {
        using var doc = WordprocessingDocument.Open(docxPath, isEditable: true);
        var body = doc.MainDocumentPart?.Document?.Body;
        if (body == null) return;

        var marker = body.Descendants<Paragraph>()
            .FirstOrDefault(p => string.Concat(p.Descendants<Text>().Select(t => t.Text))
                                     .Contains(HorizontalGateMarker));
        if (marker == null)
        {
            _logger.LogDebug("ExpandHorizontalGateTable: marker '{M}' not found in template", HorizontalGateMarker);
            return;
        }

        _logger.LogDebug("ExpandHorizontalGateTable: found marker, gates={Count}", gates.Count);

        if (gates.Count > 0)
        {
            var table = BuildGateTableHorizontal(gates);
            marker.InsertBeforeSelf(table);
        }

        // Always remove marker paragraph — even when no gate data
        marker.Remove();
        doc.MainDocumentPart!.Document.Save();
    }

    private static Table BuildGateTableHorizontal(List<GateTotalViewModel> gates)
    {
        var tbl = new Table(new TableProperties(new TableBorders(
            new TopBorder    { Val = BorderValues.Single, Size = 4 },
            new BottomBorder { Val = BorderValues.Single, Size = 4 },
            new LeftBorder   { Val = BorderValues.Single, Size = 4 },
            new RightBorder  { Val = BorderValues.Single, Size = 4 },
            new InsideHorizontalBorder { Val = BorderValues.Single, Size = 4 },
            new InsideVerticalBorder   { Val = BorderValues.Single, Size = 4 }
        )));

        var headerRow = new TableRow();
        var dataRow   = new TableRow();

        foreach (var gate in gates)
        {
            headerRow.AppendChild(MakeTableCell(gate.TENCUAVL ?? "", bold: true));
            dataRow.AppendChild(MakeTableCell(gate.SOLUONGTHUCTE?.ToString("N2") ?? ""));
        }

        tbl.AppendChild(headerRow);
        tbl.AppendChild(dataRow);
        return tbl;
    }

    private static TableCell MakeTableCell(string text, bool bold = false)
    {
        var rpr = bold ? new RunProperties(new Bold()) : null;
        var run = new Run(new Text(text) { Space = DocumentFormat.OpenXml.SpaceProcessingModeValues.Preserve });
        if (rpr != null) run.PrependChild(rpr);
        return new TableCell(new Paragraph(run));
    }

    // ── Split-run normalizer ────────────────────────────────────────────────

    /// <summary>
    /// Word often splits a {{placeholder}} across multiple XML runs due to spell-check,
    /// autocorrect, or mixed formatting. MiniWord only replaces single-run placeholders,
    /// so we merge the affected runs before templating.
    /// </summary>
    private static void MergeSplitRuns(string docxPath)
    {
        using var doc = WordprocessingDocument.Open(docxPath, isEditable: true);
        var body = doc.MainDocumentPart?.Document?.Body;
        if (body == null) return;

        foreach (var para in body.Descendants<Paragraph>())
            NormalizeParagraph(para);

        doc.MainDocumentPart!.Document.Save();
    }

    private static readonly Regex PlaceholderRegex = new(@"\{\{[^}]+\}\}", RegexOptions.Compiled);

    private static void NormalizeParagraph(Paragraph para)
    {
        var runs = para.Elements<Run>().ToList();
        if (runs.Count < 2) return;

        var runTexts = runs
            .Select(r => string.Concat(r.Elements<Text>().Select(t => t.Text)))
            .ToList();

        var combined = string.Concat(runTexts);
        if (!combined.Contains("{{")) return;

        // Map each character position → run index
        var charToRun = new int[combined.Length];
        int pos = 0;
        for (int ri = 0; ri < runTexts.Count; ri++)
            for (int ci = 0; ci < runTexts[ri].Length; ci++)
                charToRun[pos++] = ri;

        // Find placeholders that span more than one run
        var merges = new List<(int From, int To)>();
        foreach (Match m in PlaceholderRegex.Matches(combined))
        {
            if (m.Length == 0) continue;
            int s = charToRun[m.Index];
            int e = charToRun[m.Index + m.Length - 1];
            if (s != e) merges.Add((s, e));
        }

        if (merges.Count == 0) return;

        // Process right-to-left so indices remain valid after each merge
        foreach (var (from, to) in merges.OrderByDescending(x => x.From))
        {
            var mergedText = string.Concat(runTexts.GetRange(from, to - from + 1));

            // Replace text in the first run of the group
            var firstRun = runs[from];
            foreach (var t in firstRun.Elements<Text>().ToList()) t.Remove();
            firstRun.AppendChild(new Text(mergedText)
            {
                Space = DocumentFormat.OpenXml.SpaceProcessingModeValues.Preserve
            });

            // Remove the other runs
            for (int i = from + 1; i <= to; i++) runs[i].Remove();
            runs.RemoveRange(from + 1, to - from);
            runTexts.RemoveRange(from + 1, to - from);
            runTexts[from] = mergedText;
        }
    }
}
