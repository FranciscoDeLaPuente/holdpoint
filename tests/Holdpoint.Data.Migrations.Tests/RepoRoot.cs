namespace Holdpoint.Data.Migrations.Tests;

/// <summary>Localiza la raíz del repositorio buscando Holdpoint.sln hacia arriba.</summary>
internal static class RepoRoot
{
    public static string Find()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Holdpoint.sln")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new InvalidOperationException("No se encuentra Holdpoint.sln hacia arriba desde " + AppContext.BaseDirectory);
    }
}
