namespace StoryCADLib.ViewModels.Tools;

public partial class PrintReportDialogVM
{
    /// <summary>
    ///     iPadOS spike: no print dialog yet (UIPrintInteractionController is the later work),
    ///     so Print falls back to the PDF export, the same as the Linux desktop head.
    /// </summary>
    private async void StartPrintMenu()
    {
        if (_isPrinting)
        {
            return;
        }

        _isPrinting = true;
        try
        {
            await ExportReportsToPdfAsync();
        }
        finally
        {
            _isPrinting = false;
        }
    }
}
