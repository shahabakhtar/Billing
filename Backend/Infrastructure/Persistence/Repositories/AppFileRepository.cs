using Billing.Application.Abstractions;
using Billing.Core.Domain.Entities.Files;
using Billing.Infrastructure.Injectors;

namespace Billing.Infrastructure.Persistence.Repositories;

public sealed class AppFileRepository : GenericRepository<AppFile>, IAppFileRepository
{
    public AppFileRepository(BaseInjector<AppFile> baseInjector) : base(baseInjector)
    {
    }
}
