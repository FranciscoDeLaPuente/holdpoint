using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Holdpoint.SampleServer;

/// <summary>Las cinco herramientas del gestor de tareas de ejemplo.</summary>
[McpServerToolType]
public sealed class TaskTools(TaskStore store)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    private static CallToolResult Ok(object value) =>
        new() { Content = [new TextContentBlock { Text = JsonSerializer.Serialize(value, Json) }] };

    private static CallToolResult NotFound(int id) =>
        new() { IsError = true, Content = [new TextContentBlock { Text = $"No existe la tarea {id}." }] };

    private static CallToolResult Invalid(string message) =>
        new() { IsError = true, Content = [new TextContentBlock { Text = message }] };

    [McpServerTool(Name = "list_tasks", ReadOnly = true)]
    [Description("Lista todas las tareas, también las archivadas.")]
    public CallToolResult ListTasks() => Ok(store.List());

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

    [McpServerTool(Name = "archive_task", ReadOnly = false, Destructive = true)]
    [Description("Archiva una tarea y devuelve la tarea archivada.")]
    public CallToolResult ArchiveTask([Description("Identificador de la tarea.")] int id)
    {
        var archived = store.Update(id, t => t with { Archived = true });
        return archived is null ? NotFound(id) : Ok(archived);
    }

    [McpServerTool(Name = "delete_task", ReadOnly = false, Destructive = true)]
    [Description("Elimina una tarea de forma definitiva.")]
    public CallToolResult DeleteTask([Description("Identificador de la tarea.")] int id) =>
        store.Delete(id) ? Ok(new { id, deleted = true }) : NotFound(id);

    private static bool ValidDate(string? date) =>
        date is null || DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
}
