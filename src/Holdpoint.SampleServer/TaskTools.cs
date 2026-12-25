using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Holdpoint.SampleServer;

/// <summary>Las cinco herramientas del gestor de tareas de ejemplo.</summary>
/// <param name="store">Almacén de tareas en memoria.</param>
[McpServerToolType]
public sealed class TaskTools(TaskStore store)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    // Los fallos de la herramienta vuelven como resultado con IsError (no como excepción de protocolo), como espera un cliente MCP.
    private static CallToolResult Ok(object value) =>
        new() { Content = [new TextContentBlock { Text = JsonSerializer.Serialize(value, Json) }] };

    private static CallToolResult NotFound(int id) =>
        new() { IsError = true, Content = [new TextContentBlock { Text = $"No existe la tarea {id}." }] };

    private static CallToolResult Invalid(string message) =>
        new() { IsError = true, Content = [new TextContentBlock { Text = message }] };

    /// <summary>Lista todas las tareas, también las archivadas.</summary>
    /// <returns>Las tareas como JSON.</returns>
    [McpServerTool(Name = "list_tasks", ReadOnly = true)]
    [Description("Lista todas las tareas, también las archivadas.")]
    public CallToolResult ListTasks() => Ok(store.List());

    /// <summary>Crea una tarea nueva.</summary>
    /// <param name="title">Título de la tarea.</param>
    /// <param name="due_date">Fecha límite <c>yyyy-MM-dd</c>, opcional.</param>
    /// <returns>La tarea creada, o un error de herramienta si los datos no valen.</returns>
    [McpServerTool(Name = "create_task", ReadOnly = false, Destructive = false)]
    [Description("Crea una tarea nueva y devuelve la tarea creada.")]
    public CallToolResult CreateTask(
        [Description("Título de la tarea.")] string title,
        [Description("Fecha límite en formato yyyy-MM-dd (opcional).")] string? due_date = null)
    {
        if (string.IsNullOrWhiteSpace(title)) return Invalid("El título de la tarea no puede estar vacío.");
        if (!ValidDate(due_date)) return Invalid("La fecha debe tener el formato yyyy-MM-dd.");
        return Ok(store.Create(title, due_date));
    }

    /// <summary>Edita el título y/o la fecha límite de una tarea.</summary>
    /// <param name="id">Identificador de la tarea.</param>
    /// <param name="title">Título nuevo, opcional.</param>
    /// <param name="due_date">Fecha límite nueva <c>yyyy-MM-dd</c>, opcional.</param>
    /// <returns>La tarea editada, o un error de herramienta si los datos no valen o la tarea no existe.</returns>
    [McpServerTool(Name = "edit_task")]
    [Description("Edita el título y/o la fecha límite de una tarea y devuelve la tarea editada.")]
    public CallToolResult EditTask(
        [Description("Identificador de la tarea.")] int id,
        [Description("Título nuevo de la tarea (opcional).")] string? title = null,
        [Description("Fecha límite nueva en formato yyyy-MM-dd (opcional).")] string? due_date = null)
    {
        if (title is null && due_date is null) return Invalid("Indica al menos title o due_date.");
        if (title is not null && string.IsNullOrWhiteSpace(title)) return Invalid("El título de la tarea no puede estar vacío.");
        if (!ValidDate(due_date)) return Invalid("La fecha debe tener el formato yyyy-MM-dd.");
        var edited = store.Update(id, t => t with
        {
            Title = title ?? t.Title,
            DueDate = due_date ?? t.DueDate,
        });
        return edited is null ? NotFound(id) : Ok(edited);
    }

    /// <summary>Archiva una tarea.</summary>
    /// <param name="id">Identificador de la tarea.</param>
    /// <returns>La tarea archivada, o un error de herramienta si no existe.</returns>
    [McpServerTool(Name = "archive_task", ReadOnly = false, Destructive = true)]
    [Description("Archiva una tarea y devuelve la tarea archivada.")]
    public CallToolResult ArchiveTask([Description("Identificador de la tarea.")] int id)
    {
        var archived = store.Update(id, t => t with { Archived = true });
        return archived is null ? NotFound(id) : Ok(archived);
    }

    /// <summary>Elimina una tarea de forma definitiva.</summary>
    /// <param name="id">Identificador de la tarea.</param>
    /// <returns>Confirmación del borrado, o un error de herramienta si no existe.</returns>
    [McpServerTool(Name = "delete_task", ReadOnly = false, Destructive = true)]
    [Description("Elimina una tarea de forma definitiva.")]
    public CallToolResult DeleteTask([Description("Identificador de la tarea.")] int id) =>
        store.Delete(id) ? Ok(new { id, deleted = true }) : NotFound(id);

    private static bool ValidDate(string? date) =>
        date is null || DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
}
