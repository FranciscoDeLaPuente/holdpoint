using System.Xml.Linq;
using Dapper;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Npgsql;

namespace Holdpoint.Bff.Data;

/// <summary>
/// Guarda las claves de Data Protection en la tabla data_protection_keys (AD-14), para que todas las
/// instancias del bff y los reinicios compartan las de la cookie. La conexión se abre en cada operación.
/// </summary>
public sealed class DataProtectionKeyRepository(NpgsqlDataSource dataSource, SqlCatalog catalog) : IXmlRepository
{
    public IReadOnlyCollection<XElement> GetAllElements()
    {
        using var connection = dataSource.OpenConnection();
        return connection.Query<string>(catalog.Get("data_protection_keys_list"))
            .Select(xml => XElement.Parse(xml))
            .ToList();
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        using var connection = dataSource.OpenConnection();
        connection.Execute(catalog.Get("data_protection_keys_insert"), new
        {
            id = Guid.CreateVersion7(),
            friendlyName,
            xml = element.ToString(SaveOptions.DisableFormatting),
        });
    }
}
