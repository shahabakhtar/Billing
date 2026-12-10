using Billing.Application.Abstractions;
using Billing.Application.DTO;
using Billing.Application.Exceptions;
using Billing.Application.Pagination;
using Billing.Application.Specifications;

namespace Billing.Application.Services;

/// <summary>Gateways are defined in code; admins can only view them. Regions choose which ones customers are offered.</summary>
public sealed class GatewayService
{
    public const int MaxPageSize = 100;

    private readonly IGatewayRepository _gateways;

    public GatewayService(IGatewayRepository gateways)
    {
        _gateways = gateways;
    }

    public Task<PaginatedResponse<GatewayDto>> GetList(PaginationRequest? request)
    {
        var specification = new GatewaySpecification
        {
            SearchTerm = string.IsNullOrWhiteSpace(request?.SearchTerm) ? null : request.SearchTerm
        };
        specification.BindFilters(request?.Filters);
        var page = new PaginationRequest
        {
            PageNumber = Math.Max(1, request?.PageNumber ?? 1),
            PageSize = Math.Clamp(request?.PageSize ?? 10, 1, MaxPageSize)
        };

        return _gateways.GetPaginatedListBySpec(specification, page, gateway => new GatewayDto
        {
            Id = gateway.Id,
            Code = gateway.Code,
            Name = gateway.Name,
            IsCash = gateway.IsCash,
            IsMerchantOfRecord = gateway.IsMerchantOfRecord,
            SupportsSubscriptions = gateway.SupportsSubscriptions,
            SupportsSeats = gateway.SupportsSeats,
            IsActive = gateway.IsActive
        });
    }

    public async Task<GatewayDetailsDto> Get(Guid id, CancellationToken cancellationToken = default)
        => await _gateways.GetDetailsAsync(id, cancellationToken) ?? throw new NotFoundException("Gateway", id);
}
