namespace SmartTransit.UnitTests.Fakes;

/// <summary>Atribui o Id que normalmente vem do banco.</summary>
internal static class EntityId
{
    public static T With<T>(T entity, long id) where T : class
    {
        typeof(T).GetProperty("Id")!.SetValue(entity, id);
        return entity;
    }
}
