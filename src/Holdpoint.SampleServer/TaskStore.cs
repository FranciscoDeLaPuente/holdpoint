namespace Holdpoint.SampleServer;

/// <summary>Una tarea del gestor de ejemplo.</summary>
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

    public IReadOnlyList<TaskItem> List()
    {
        lock (_lock) return [.. _tasks];
    }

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
    public TaskItem? Update(int id, Func<TaskItem, TaskItem> change)
    {
        lock (_lock)
        {
            var index = _tasks.FindIndex(t => t.Id == id);
            if (index < 0) return null;
            return _tasks[index] = change(_tasks[index]);
        }
    }

    public bool Delete(int id)
    {
        lock (_lock) return _tasks.RemoveAll(t => t.Id == id) > 0;
    }
}
