using Billing.Core.Domain.Common;
using Billing.Infrastructure.Persistence;
using FluentValidation;

namespace Billing.Infrastructure.Validation;

public class GenericEntityValidator<T> : AbstractValidator<T> where T : class, IEntity
{
    public GenericEntityValidator(AppDbContext context)
    {
        _ = context;
    }
}
