using System.Net;
using Xunit;

namespace Holdpoint.Bff.Tests;

/// <summary>
/// Usuarios de HP_USERS__n__* al arrancar (spec 0.5.1, Always): un rol desconocido o un usuario incompleto
/// impide arrancar. Una sección con los cuatro valores vacíos (lo que pasa compose cuando el fichero de
/// entorno trae menos usuarios) se ignora.
/// </summary>
public class UserStoreMatrixTests
{
    private static string NewPassword() => "prueba-" + Guid.NewGuid().ToString("N");

    private static UserSpec Valid(string name) => new(name, "Nombre de " + name, NewPassword(), "Auditor");

    private static IReadOnlyList<UserSpec> UsersFor(string caso) => caso switch
    {
        "rol desconocido" => [Valid("a"), new UserSpec("b", "Nombre de b", NewPassword(), "Admn")],
        "rol numérico" => [Valid("a"), new UserSpec("b", "Nombre de b", NewPassword(), "1")],
        "falta DISPLAY_NAME" => [Valid("a"), new UserSpec("b", "", NewPassword(), "Admin")],
        "nombre repetido" => [Valid("a"), new UserSpec("a", "Otro nombre", NewPassword(), "Admin")],
        _ => throw new ArgumentOutOfRangeException(nameof(caso)),
    };

    private static IEnumerable<string> Messages(Exception? ex)
    {
        for (; ex is not null; ex = ex.InnerException)
        {
            yield return ex.Message;
            if (ex is AggregateException agg)
            {
                foreach (var inner in agg.InnerExceptions.SelectMany(Messages))
                {
                    yield return inner;
                }
            }
        }
    }

    [Theory]
    [InlineData("rol desconocido")]
    [InlineData("rol numérico")]
    [InlineData("falta DISPLAY_NAME")]
    [InlineData("nombre repetido")]
    public async Task Matrix_usuario_invalido_impide_arrancar(string caso)
    {
        await using var app = new BffFactory(users: UsersFor(caso));

        var ex = Record.Exception(() => app.CreateApiClient());

        Assert.True(ex is not null, $"{caso}: el bff arrancó");
        Assert.True(Messages(ex).Any(m => m.Contains("HP_USERS", StringComparison.Ordinal)),
            $"{caso}: el fallo no nombra HP_USERS: {ex}");
    }

    [Fact]
    public async Task Matrix_seccion_de_usuario_con_los_cuatro_valores_vacios_se_ignora_y_el_bff_arranca()
    {
        var first = Valid("primero");
        var last = new UserSpec("ultimo", "Último", NewPassword(), "Admin,Approver");
        await using var app = new BffFactory(users: [first, new UserSpec("", "", "", ""), last]);
        using var client = app.CreateApiClient();

        foreach (var user in new[] { first, last })
        {
            using var login = await Api.LoginAsync(client, user.Name, user.Password);
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            Assert.Equal(user.DisplayName, (await Api.JsonAsync(login)).GetProperty("displayName").GetString());
        }
    }
}
