using AutoMapper;

namespace Billing.Application.Profiles;

// Room for simple one-to-one mappings (CreateMap<Entity, Dto>()). Existing mappings stay hand-written: several carry
// logic (ordering, lookups, computed fields) that a profile would silently drop.
public sealed class PlanProfile : Profile
{
    public PlanProfile()
    {
    }
}
