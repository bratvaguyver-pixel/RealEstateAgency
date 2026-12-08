
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RealEstateAgency.Data;
using RealEstateAgency.Models;
using RealEstateAgency.Models.Enums;
using RealEstateAgency.Models.Profiles;
using RealEstateAgency.ViewModels;
using RequestEntity = RealEstateAgency.Models.Request;

namespace RealEstateAgency.Controllers;

[Authorize]
public class RequestsController : Controller
{
    private readonly ApplicationDbContext _dbContext;

    public RequestsController(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    // Обычная заявка на подбор недвижимости.
    [Authorize(Roles = UserRoles.Client)]
    [HttpGet]
    public IActionResult Create()
    {
        return View(new RequestCreateViewModel());
    }

    [Authorize(Roles = UserRoles.Client)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(RequestCreateViewModel model)
    {
        if (model.DealType.HasValue &&
            !Enum.IsDefined(typeof(DealType), model.DealType.Value))
        {
            ModelState.AddModelError(
                nameof(model.DealType),
                "Выбран некорректный тип сделки.");
        }

        if (model.PropertyType.HasValue &&
            !Enum.IsDefined(typeof(PropertyType), model.PropertyType.Value))
        {
            ModelState.AddModelError(
                nameof(model.PropertyType),
                "Выбран некорректный тип недвижимости.");
        }

        if (model.MinPrice > model.MaxPrice &&
            model.MinPrice.HasValue &&
            model.MaxPrice.HasValue)
        {
            ModelState.AddModelError(
                nameof(model.MaxPrice),
                "Максимальный бюджет не может быть меньше минимального.");
        }

        if (model.MinArea > model.MaxArea &&
            model.MinArea.HasValue &&
            model.MaxArea.HasValue)
        {
            ModelState.AddModelError(
                nameof(model.MaxArea),
                "Максимальная площадь не может быть меньше минимальной.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var client = await GetCurrentClientAsync();

        if (client == null)
        {
            return Forbid();
        }

        var realtor = await GetLeastBusyActiveRealtorAsync();

        var request = new RequestEntity
        {
            ClientProfileId = client.Id,
            RealtorProfileId = realtor?.Id,
            DealType = model.DealType!.Value,
            PropertyType = model.PropertyType,
            PreferredDistrict = model.PreferredDistrict?.Trim(),
            MinPrice = model.MinPrice,
            MaxPrice = model.MaxPrice,
            MinArea = model.MinArea,
            MaxArea = model.MaxArea,
            RoomCount = model.RoomCount,
            Description = model.Description?.Trim(),
            Status = RequestStatus.New,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.Requests.Add(request);
        await _dbContext.SaveChangesAsync();

        TempData["SuccessMessage"] = realtor == null
            ? "Заявка создана. Сейчас нет активных риелторов, заявка ожидает назначения."
            : "Заявка успешно создана и назначена риелтору.";

        return RedirectToAction(nameof(MyRequests));
    }

    // Быстрая заявка на покупку конкретного объекта.
    [Authorize(Roles = UserRoles.Client)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateForProperty(
        int propertyId,
        string? description)
    {
        if (description?.Length > 3000)
        {
            TempData["Error"] =
                "Комментарий не должен превышать 3000 символов.";

            return RedirectToAction(
                "Details",
                "Properties",
                new { id = propertyId });
        }

        var property = await _dbContext.Properties
            .Include(item => item.Realtor)
            .ThenInclude(realtor => realtor.User)
            .FirstOrDefaultAsync(item =>
                item.Id == propertyId &&
                item.Status == PropertyStatus.Available);

        if (property == null)
        {
            TempData["Error"] =
                "Объект больше недоступен для оформления заявки.";

            return RedirectToAction("Index", "Properties");
        }

        var client = await GetCurrentClientAsync();

        if (client == null)
        {
            return Forbid();
        }

        // Сначала назначаем активного риелтора объекта.
        // Если его аккаунт заблокирован, выбираем другого активного риелтора.
        var realtor = property.Realtor.Status == RealtorStatus.Active &&
                      property.Realtor.User.IsActive
            ? property.Realtor
            : await GetLeastBusyActiveRealtorAsync();

        var request = new RequestEntity
        {
            ClientProfileId = client.Id,
            RealtorProfileId = realtor?.Id,
            PropertyId = property.Id,
            DealType = DealType.PurchaseSale,
            PropertyType = property.Type,
            PreferredDistrict = property.District,
            Description = string.IsNullOrWhiteSpace(description)
                ? null
                : description.Trim(),
            Status = RequestStatus.New,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.Requests.Add(request);
        await _dbContext.SaveChangesAsync();

        TempData["SuccessMessage"] = realtor == null
            ? "Заявка на покупку создана. Она ожидает назначения риелтора."
            : "Ваша заявка на покупку успешно отправлена.";

        return RedirectToAction(nameof(MyRequests));
    }

    // Заявки текущего клиента.
    [Authorize(Roles = UserRoles.Client)]
    [HttpGet]
    public async Task<IActionResult> MyRequests()
    {
        var client = await GetCurrentClientAsync();

        if (client == null)
        {
            return Forbid();
        }

        var requests = await _dbContext.Requests
            .AsNoTracking()
            .Where(request => request.ClientProfileId == client.Id)
            .OrderByDescending(request => request.CreatedAt)
            .Select(request => new RequestListItemViewModel
            {
                Id = request.Id,
                DealType = request.DealType,
                PropertyType = request.PropertyType,
                PreferredDistrict = request.PreferredDistrict,
                MinPrice = request.MinPrice,
                MaxPrice = request.MaxPrice,
                MinArea = request.MinArea,
                MaxArea = request.MaxArea,
                RoomCount = request.RoomCount,
                Description = request.Description,
                Status = request.Status,
                CreatedAt = request.CreatedAt,
                RealtorName = request.Realtor == null
                    ? null
                    : request.Realtor.User.FirstName + " " +
                      request.Realtor.User.LastName,
                PropertyId = request.PropertyId,
                PropertyAddress = request.Property == null
                    ? null
                    : request.Property.Address,
                PropertyPrice = request.Property == null
                    ? null
                    : request.Property.Price
            })
            .ToListAsync();

        return View(new RequestListViewModel
        {
            Requests = requests
        });
    }

    // Заявки текущего риелтора.
    [Authorize(Roles = UserRoles.Realtor)]
    [HttpGet]
    public async Task<IActionResult> Assigned()
    {
        string userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        var realtor = await _dbContext.RealtorProfiles
            .FirstOrDefaultAsync(profile => profile.UserId == userId);

        if (realtor == null)
        {
            return Forbid();
        }

        var requests = await _dbContext.Requests
            .AsNoTracking()
            .Where(request => request.RealtorProfileId == realtor.Id)
            .OrderByDescending(request => request.CreatedAt)
            .Select(request => new RequestListItemViewModel
            {
                Id = request.Id,
                DealType = request.DealType,
                PropertyType = request.PropertyType,
                PreferredDistrict = request.PreferredDistrict,
                MinPrice = request.MinPrice,
                MaxPrice = request.MaxPrice,
                MinArea = request.MinArea,
                MaxArea = request.MaxArea,
                RoomCount = request.RoomCount,
                Description = request.Description,
                Status = request.Status,
                CreatedAt = request.CreatedAt,
                ClientName = request.Client.User.FirstName + " " +
                             request.Client.User.LastName,
                PropertyId = request.PropertyId,
                PropertyAddress = request.Property == null
                    ? null
                    : request.Property.Address,
                PropertyPrice = request.Property == null
                    ? null
                    : request.Property.Price
            })
            .ToListAsync();

        return View(new RequestListViewModel
        {
            Requests = requests
        });
    }

    // Изменение статуса заявки.
    [Authorize(Roles = UserRoles.Realtor)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(
        int id,
        RequestStatus status)
    {
        if (!Enum.IsDefined(typeof(RequestStatus), status))
        {
            return BadRequest();
        }

        string userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        var realtor = await _dbContext.RealtorProfiles
            .FirstOrDefaultAsync(profile => profile.UserId == userId);

        if (realtor == null)
        {
            return Forbid();
        }

        var request = await _dbContext.Requests
            .FirstOrDefaultAsync(item =>
                item.Id == id &&
                item.RealtorProfileId == realtor.Id);

        if (request == null)
        {
            return NotFound();
        }

        request.Status = status;
        request.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync();

        TempData["SuccessMessage"] =
            "Статус заявки успешно обновлён.";

        return RedirectToAction(nameof(Assigned));
    }

    // Получение профиля текущего клиента.
    private Task<ClientProfile?> GetCurrentClientAsync()
    {
        string userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        return _dbContext.ClientProfiles
            .FirstOrDefaultAsync(profile => profile.UserId == userId);
    }

    // Выбор активного риелтора с наименьшим количеством открытых заявок.
    private Task<RealtorProfile?> GetLeastBusyActiveRealtorAsync()
    {
        return _dbContext.RealtorProfiles
            .Where(profile =>
                profile.Status == RealtorStatus.Active &&
                profile.User.IsActive)
            .OrderBy(profile => _dbContext.Requests.Count(request =>
                request.RealtorProfileId == profile.Id &&
                (request.Status == RequestStatus.New ||
                 request.Status == RequestStatus.InProgress)))
            .ThenBy(profile => profile.Id)
            .FirstOrDefaultAsync();
    }
}
