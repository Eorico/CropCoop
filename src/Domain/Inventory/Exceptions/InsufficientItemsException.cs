using Domain.Common;

namespace Domain.Inventory.Exceptions;

public sealed class InsufficientItemsException : DomainException
{
    public string ItemCode { get; }
    public int Needed { get; }
    public int Available { get; }

    public InsufficientItemsException(string itemCode, int needed, int available)
        : base($"Not enough {itemCode}: need {needed}, have {available}.")
    {
        ItemCode = itemCode;
        Needed = needed;
        Available = available;
    }
}
