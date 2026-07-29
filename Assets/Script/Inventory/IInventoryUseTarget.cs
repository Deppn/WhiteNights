public interface IInventoryUseTarget
{
    string GetTargetHint();

    bool TryUseItem(
        InventoryItemData selectedItem,
        out string resultMessage
    );
}