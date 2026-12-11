namespace WarehouseShared;

/// <summary>Veröffentlicht Events (Commands) auf der Message Queue. In Tests wird dies ersetzt.</summary>
public interface IEventPublisher
{
    void Publish(string routingKey, object data);
}
