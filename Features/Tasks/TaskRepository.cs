using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using TaskManagementApi.Features.Tasks.Models;
using TaskManagementApi.Shared.Database;

namespace TaskManagementApi.Features.Tasks;

public class TaskRepository : ITaskRepository
{
    private static readonly Dictionary<string, Func<IQueryable<TaskItem>, bool, IQueryable<TaskItem>>> _sortOptions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["created"] = (query, ascending) =>
                ascending ? query.OrderBy(t => t.CreatedAt) : query.OrderByDescending(t => t.CreatedAt),
            ["due"] = (query, ascending) =>
                ascending
                    ? query.OrderBy(t => t.DueDate ?? DateTime.MaxValue)
                    : query.OrderByDescending(t => t.DueDate ?? DateTime.MinValue),
            ["priority"] = (query, ascending) =>
                ascending ? query.OrderBy(t => t.Priority) : query.OrderByDescending(t => t.Priority),
            ["title"] = (query, ascending) =>
                ascending ? query.OrderBy(t => t.Title) : query.OrderByDescending(t => t.Title)
        };

    private readonly TaskManagementContext _context;
    private readonly ILogger<TaskRepository> _logger;

    // Primary constructor used by DI
    public TaskRepository(TaskManagementContext context, ILogger<TaskRepository> logger)
    {
        _context = context;
        _logger = logger ?? NullLogger<TaskRepository>.Instance;
    }

    // Back-compat constructor for tests that instantiate repository directly
    public TaskRepository(TaskManagementContext context) : this(context, NullLogger<TaskRepository>.Instance) { }

    public async Task<(IReadOnlyList<TaskItem> Items, int TotalCount)> GetTasksAsync(
        int pageNumber,
        int pageSize,
        TaskItemStatus? status,
        TaskPriority? priority,
        string? sortBy,
        bool ascending
    )
    {
        _logger.LogDebug("GetTasksAsync called: page {PageNumber}, size {PageSize}, status {Status}, priority {Priority}, sortBy {SortBy}, ascending {Ascending}",
            pageNumber, pageSize, status?.ToString() ?? "(any)", priority?.ToString() ?? "(any)", sortBy ?? "created", ascending);

        var query = _context.Tasks.AsNoTracking().AsQueryable();

        if (status.HasValue)
        {
            query = query.Where(task => task.Status == status.Value);
        }

        if (priority.HasValue)
        {
            query = query.Where(task => task.Priority == priority.Value);
        }

        var totalRecords = await query.CountAsync();

        if (!string.IsNullOrWhiteSpace(sortBy) && _sortOptions.TryGetValue(sortBy, out var sort))
        {
            query = sort(query, ascending);
        }
        else
        {
            query = ascending
                ? query.OrderBy(task => task.CreatedAt)
                : query.OrderByDescending(task => task.CreatedAt);
        }

        var items = await query
            .Skip(Math.Max(pageNumber - 1, 0) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        _logger.LogDebug("GetTasksAsync returning {Count} items (total {Total})", items.Count, totalRecords);

        return (items, totalRecords);
    }

    public async Task<TaskItem?> GetTaskByIdAsync(Guid id)
    {
        _logger.LogDebug("GetTaskByIdAsync called for id {Id}", id);
        var task = await _context.Tasks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id);
        if (task is null)
        {
            _logger.LogInformation("Task not found: {Id}", id);
        }
        else
        {
            _logger.LogDebug("Retrieved task {Id}", id);
        }

        return task;
    }

    public async Task<TaskItem> CreateTaskAsync(TaskItem task)
    {
        _logger.LogInformation("Creating new task: {Title}", task.Title);

        if (task.Id == Guid.Empty)
        {
            task.Id = Guid.NewGuid();
        }

        var now = DateTime.UtcNow;
        task.CreatedAt = now;
        task.UpdatedAt = now;

        await _context.Tasks.AddAsync(task);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Created task {Id}", task.Id);

        return task;
    }

    public async Task<TaskItem?> UpdateTaskAsync(TaskItem task)
    {
        _logger.LogInformation("Updating task {Id}", task.Id);

        var existing = await _context.Tasks.FirstOrDefaultAsync(t => t.Id == task.Id);
        if (existing is null)
        {
            _logger.LogInformation("Cannot update - task not found: {Id}", task.Id);
            return null;
        }

        existing.Title = task.Title;
        existing.Description = task.Description;
        existing.Status = task.Status;
        existing.Priority = task.Priority;
        existing.DueDate = task.DueDate;
        existing.Tags = new List<string>(task.Tags ?? Enumerable.Empty<string>());
        existing.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        _logger.LogInformation("Updated task {Id}", task.Id);

        return existing;
    }

    public async Task<bool> DeleteTaskAsync(Guid id)
    {
        _logger.LogInformation("Deleting task {Id}", id);
        var existing = await _context.Tasks.FindAsync(id);
        if (existing is null)
        {
            _logger.LogInformation("Cannot delete - task not found: {Id}", id);
            return false;
        }

        _context.Tasks.Remove(existing);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Deleted task {Id}", id);
        return true;
    }
}
