namespace Holdpoint.SampleServer;

/// <summary>Una tarea del gestor de ejemplo.</summary>
/// <param name="Id">Identificador numérico, asignado por el almacén.</param>
/// <param name="Title">Título de la tarea.</param>
/// <param name="DueDate">Fecha límite en formato <c>yyyy-MM-dd</c>, o <c>null</c> si no tiene.</param>
/// <param name="Archived">Si la tarea está archivada.</param>
public sealed record TaskItem(int Id, string Title, string? DueDate, bool Archived);

/// <summary>Almacén de tareas en memoria: se reinicia con el proceso.</summary>
public sealed class TaskStore
{
    private readonly object _lock = new();
    private readonly List<TaskItem> _tasks =
    [
        new(1, "Revisar el contrato de soporte", "2026-12-18", false),
        new(2, "Preparar la demo del viernes", "2026-12-18", false),
        new(3, "Actualizar la documentación de la API", null, false),
        new(4, "Revisar el contrato de soporte", null, false),
        new(5, "Responder al correo de facturación", "2026-12-15", false),
        new(6, "Preparar la demo del viernes", null, false),
        new(7, "Renovar el certificado del servidor", "2026-12-31", false),
        new(8, "Ordenar el tablero de tareas", null, false),
        new(9, "Planificar la reunión trimestral", "2027-01-10", false),
        new(10, "Archivar los informes antiguos", null, false),
    ];
    private int _nextId = 11;

    /// <summary>Copia de todas las tareas, también las archivadas.</summary>
    /// <returns>Las tareas en orden de creación.</returns>
    public IReadOnlyList<TaskItem> List()
    {
        lock (_lock) return [.. _tasks];
    }

    /// <summary>Crea una tarea con el siguiente identificador.</summary>
    /// <param name="title">Título de la tarea.</param>
    /// <param name="dueDate">Fecha límite opcional.</param>
    /// <returns>La tarea creada.</returns>
    public TaskItem Create(string title, string? dueDate)
    {
        lock (_lock)
        {
            var task = new TaskItem(_nextId++, title, dueDate, false);
            _tasks.Add(task);
            return task;
        }
    }

    /// <summary>Aplica un cambio a la tarea; devuelve null si no existe.</summary>
    /// <param name="id">Identificador de la tarea.</param>
    /// <param name="change">Función que recibe la tarea actual y devuelve la nueva.</param>
    /// <returns>La tarea ya cambiada, o <c>null</c>.</returns>
    public TaskItem? Update(int id, Func<TaskItem, TaskItem> change)
    {
        lock (_lock)
        {
            var index = _tasks.FindIndex(t => t.Id == id);
            if (index < 0) return null;
            return _tasks[index] = change(_tasks[index]);
        }
    }

    /// <summary>Elimina una tarea de forma definitiva.</summary>
    /// <param name="id">Identificador de la tarea.</param>
    /// <returns><c>true</c> si existía.</returns>
    public bool Delete(int id)
    {
        lock (_lock) return _tasks.RemoveAll(t => t.Id == id) > 0;
    }
}
