using System; // provide basic system types like DateTime and Guid
using System.Collections.Generic; // provide collection interfaces like IReadOnlyList
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using TaskManagementApi.Features.Tasks.Models; // include task domain models

namespace TaskManagementApi.Features.Tasks; // declare namespace for task-related services

public class TaskService : ITaskService // service that implements business logic for tasks
{
    private readonly ITaskRepository _taskRepository; // repository to perform persistence operations
    private readonly ILogger<TaskService> _logger; // logger for diagnostics

    private const int DefaultPageSize = 10; // default fallback page size

    // Primary constructor used by DI
    public TaskService(ITaskRepository taskRepository, ILogger<TaskService>? logger)
    {
        _taskRepository = taskRepository;
        _logger = logger ?? NullLogger<TaskService>.Instance;
    }

    // Back-compat constructor for tests that instantiate service directly
    public TaskService(ITaskRepository taskRepository) : this(taskRepository, NullLogger<TaskService>.Instance) { }

    public Task<(IReadOnlyList<TaskItem> Items, int TotalCount)> GetTasksAsync(
        int pageNumber, // requested page number
        int pageSize, // requested page size
        TaskItemStatus? status, // optional filter by status
        TaskPriority? priority, // optional filter by priority
        string? sortBy, // optional sort field name
        bool ascending // sort direction flag
    )
    {
        var normalizedPageNumber = NormalizePageNumber(pageNumber); // ensure page number is valid
        var normalizedPageSize = NormalizePageSize(pageSize); // ensure page size is valid

        _logger.LogDebug("GetTasksAsync: page={Page}, size={Size}, status={Status}, priority={Priority}, sortBy={SortBy}, asc={Asc}",
            normalizedPageNumber, normalizedPageSize, status?.ToString() ?? "(any)", priority?.ToString() ?? "(any)", sortBy ?? "created", ascending);

        return _taskRepository.GetTasksAsync(
            normalizedPageNumber, // forward normalized page number
            normalizedPageSize, // forward normalized page size
            status, // forward status filter
            priority, // forward priority filter
            sortBy, // forward sort field
            ascending // forward sort direction
        );
    }

    public async Task<TaskItem?> GetTaskByIdAsync(Guid id) // retrieve a single task by id
    {
        _logger.LogDebug("GetTaskByIdAsync: id={Id}", id);
        return await _taskRepository.GetTaskByIdAsync(id); // delegate to repository and return result
    }

    public async Task<TaskItem> CreateTaskAsync(TaskItem task) // create a new task
    {
        _logger.LogInformation("CreateTaskAsync: title={Title}", task.Title);

        EnsureIdAndTimestamps(task); // initialize id and timestamps

        var created = await _taskRepository.CreateTaskAsync(task);

        _logger.LogInformation("Created task id={Id}", created.Id);
        return created; // persist the new task and return it
    }

    public async Task<TaskItem?> UpdateTaskAsync(Guid id, TaskItem task) // update an existing task
    {
        _logger.LogInformation("UpdateTaskAsync: id={Id}, title={Title}", id, task.Title);

        // Ensure task exists
        var existing = await _taskRepository.GetTaskByIdAsync(id); // fetch existing record
        if (existing is null)
        {
            _logger.LogWarning("UpdateTaskAsync: task not found id={Id}", id);
            return null; // return null to indicate not found
        }

        // Apply updates from incoming model to the existing entity
        existing.Title = task.Title; // update title
        existing.Description = task.Description; // update description
        existing.Status = task.Status; // update status
        existing.Priority = task.Priority; // update priority
        existing.DueDate = task.DueDate; // update due date
        existing.Tags = new List<string>(task.Tags); // replace tags with a copy of incoming tags
        existing.UpdatedAt = DateTime.UtcNow; // refresh updated timestamp

        var updated = await _taskRepository.UpdateTaskAsync(existing);
        if (updated != null)
        {
            _logger.LogInformation("UpdateTaskAsync: updated id={Id}", id);
        }

        return updated; // persist changes and return updated entity
    }

    public Task<bool> DeleteTaskAsync(Guid id) // delete a task by id
    {
        _logger.LogInformation("DeleteTaskAsync: id={Id}", id);
        return _taskRepository.DeleteTaskAsync(id); // delegate deletion to repository
    }

    public async Task<TaskItem?> UpdateTaskStatusAsync(Guid id, TaskItemStatus status) // update only the status field
    {
        _logger.LogInformation("UpdateTaskStatusAsync: id={Id}, status={Status}", id, status);

        var existing = await _taskRepository.GetTaskByIdAsync(id); // fetch existing record
        if (existing is null)
        {
            _logger.LogWarning("UpdateTaskStatusAsync: task not found id={Id}", id);
            return null; // indicate not found
        }

        existing.Status = status; // set new status
        existing.UpdatedAt = DateTime.UtcNow; // update timestamp

        var updated = await _taskRepository.UpdateTaskAsync(existing);
        if (updated != null)
        {
            _logger.LogInformation("UpdateTaskStatusAsync: updated id={Id}", id);
        }

        return updated; // persist and return updated entity
    }

    private static int NormalizePageNumber(int pageNumber) => pageNumber < 1 ? 1 : pageNumber; // helper to normalize page number

    private static int NormalizePageSize(int pageSize) => pageSize is < 1 or > 100 ? DefaultPageSize : pageSize; // helper to normalize page size

    private static void EnsureIdAndTimestamps(TaskItem task)
    {
        if (task.Id == Guid.Empty)
        {
            task.Id = Guid.NewGuid();
        }

        var now = DateTime.UtcNow;
        task.CreatedAt = now;
        task.UpdatedAt = now;
    }
}
