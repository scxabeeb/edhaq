using eDhaq.Common.Helpers;
using eDhaq.Data;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace eDhaq.Web.Extensions;

public static class ServiceOptionsExtensions
{
    /// <summary>
    /// Active laundry services as dropdown options, grouped by category
    /// (rendered as &lt;optgroup&gt;) and priced in dollars, so services with the
    /// same name in different categories can be told apart.
    /// </summary>
    public static async Task<List<SelectListItem>> GetServiceOptionsAsync(this AppDbContext db)
    {
        var services = await db.LaundryServices
            .AsNoTracking()
            .Where(x => x.IsActive)
            .Select(x => new
            {
                x.Id,
                x.Name,
                x.PricePerPiece,
                x.SortOrder,
                CategoryId = x.Category.Id,
                CategoryName = x.Category.Name,
                CategorySort = x.Category.SortOrder
            })
            .ToListAsync();

        var groups = new Dictionary<int, SelectListGroup>();

        return services
            .OrderBy(x => x.CategorySort)
            .ThenBy(x => x.CategoryName)
            .ThenBy(x => x.SortOrder)
            .ThenBy(x => x.Name)
            .Select(x =>
            {
                if (!groups.TryGetValue(x.CategoryId, out var group))
                {
                    group = new SelectListGroup { Name = x.CategoryName };
                    groups[x.CategoryId] = group;
                }

                return new SelectListItem($"{x.Name} ({Money.Format(x.PricePerPiece)})", x.Id.ToString())
                {
                    Group = group
                };
            })
            .ToList();
    }
}
