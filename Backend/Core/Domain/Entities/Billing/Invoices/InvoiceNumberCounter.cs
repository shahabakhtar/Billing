using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Billing.Core.Domain.Entities.Billing;

public class InvoiceNumberCounter
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int Year { get; set; }
    public int LastNumber { get; set; }
}
