namespace VPCP.Web.Helpers;

public static class DateRangeHelper
{
    /// <summary>
    /// Resolves (from, to, effectiveFilter) from a timeFilter keyword + optional custom dates.
    /// Default is "this_month" when timeFilter is null/unknown.
    /// </summary>
    public static (DateTime From, DateTime To, string EffectiveFilter) Resolve(
        string? timeFilter, DateTime? fromDate = null, DateTime? toDate = null)
    {
        var today = DateTime.Today;
        switch (timeFilter)
        {
            case "today":
                return (today, today, "today");
            case "yesterday":
                return (today.AddDays(-1), today.AddDays(-1), "yesterday");
            case "this_week":
            {
                var mon = today.AddDays(-(int)(today.DayOfWeek == DayOfWeek.Sunday ? 6 : today.DayOfWeek - DayOfWeek.Monday));
                return (mon, today, "this_week");
            }
            case "last_week":
            {
                var thisMon = today.AddDays(-(int)(today.DayOfWeek == DayOfWeek.Sunday ? 6 : today.DayOfWeek - DayOfWeek.Monday));
                return (thisMon.AddDays(-7), thisMon.AddDays(-1), "last_week");
            }
            case "this_month":
                return (new DateTime(today.Year, today.Month, 1), today, "this_month");
            case "last_month":
            {
                var firstThis = new DateTime(today.Year, today.Month, 1);
                var to = firstThis.AddDays(-1);
                return (new DateTime(to.Year, to.Month, 1), to, "last_month");
            }
            case "custom":
            {
                var f = fromDate ?? today;
                var t = toDate ?? today;
                if (f > t) (f, t) = (t, f);
                return (f, t, "custom");
            }
            default:
                // If dates are explicitly provided without a keyword, treat as custom range
                if (fromDate.HasValue || toDate.HasValue)
                {
                    var f = fromDate ?? today;
                    var t = toDate ?? today;
                    if (f > t) (f, t) = (t, f);
                    return (f, t, "custom");
                }
                return (new DateTime(today.Year, today.Month, 1), today, "this_month");
        }
    }
}
