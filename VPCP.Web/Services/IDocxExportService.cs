using VPCP.Web.Models;

namespace VPCP.Web.Services;

public interface IDocxExportService
{
    /// <summary>
    /// Renders a DOCX template with data from the PhieuXuatDetailsViewModel.
    /// Creates output directory if it does not exist.
    /// Saves output to outputPath and returns the absolute path.
    /// Throws FileNotFoundException if templatePath does not exist.
    /// </summary>
    Task<string> RenderAsync(
        PhieuXuatDetailsViewModel vm,
        string templatePath,
        string outputPath);
}
