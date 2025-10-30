using System; // basic system types and primitives
using System.Collections.Generic; // collection interfaces and classes
using System.Linq; // LINQ extension methods for querying collections
using TaskManagementApi.Features.Tasks.DTOs; // DTO types for tasks
using TaskManagementApi.Features.Tasks.Models; // domain models for tasks
using TaskManagementApi.Shared.DTOs; // shared DTO types like paged response
using TaskManagementApi.Shared.Utilities; // input sanitization helper

namespace TaskManagementApi.Features.Tasks; // declare the namespace for task features

/// <summary>
/// Bridges HTTP-facing controllers and the domain services.
/// Responsible for translating DTOs, handling lightweight orchestration,
/// and keeping controller actions lean.
/// </summary>
public class TaskProvider // provider class that mediates between controller and service
{
    private const string DefaultSortBy = "created"; // default sort field used when none provided
    private const int MinPageNumber = 1; // minimum allowed page number
    private const int MinPageSize = 1; // minimum allowed page size
    private const int MaxPageSize = 100; // maximum allowed page size

    private readonly ILogger<TaskProvider> _logger; // logger instance for diagnostic messages
    private readonly ITaskService _taskService; // service that contains business logic

    public TaskProvider(ITaskService taskService, ILogger<TaskProvider> logger) // constructor to receive dependencies
    {
        _taskService = taskService; // store the injected task service
        _logger = logger; // store the injected logger
    }

    public async Task<PagedResponse<TaskResponseDto>> GetTasksAsync(
        int pageNumber, // requested page number
        int pageSize, // requested page size
        TaskItemStatus? status, // optional filter by status
        TaskPriority? priority, // optional filter by priority
        string? sortBy, // optional sort field
        string sortOrder // sort direction, e.g., "asc" or "desc"
    )
    {
        var ascending = IsAscending(sortOrder); // determine sorting direction

        var normalizedPageNumber = NormalizePageNumber(pageNumber); // ensure page number is valid
        var normalizedPageSize = NormalizePageSize(pageSize); // ensure page size is valid

        _logger.LogDebug(
            "Fetching tasks slice: page {PageNumber}, size {PageSize}, sort {SortBy} {SortOrder}", // structured log template
            normalizedPageNumber, // page number placeholder value
            normalizedPageSize, // page size placeholder value
            InputSanitization.SanitizeForLogging(sortBy ?? DefaultSortBy), // sanitize sort field for logging
            InputSanitization.SanitizeForLogging(sortOrder) // sanitize sort order for logging
        );

        var (items, totalCount) = await _taskService.GetTasksAsync(
            normalizedPageNumber, // pass normalized page number
            normalizedPageSize, // pass normalized page size
            status, // pass status filter
            priority, // pass priority filter
            sortBy, // pass sort field
            ascending // pass sort direction as boolean
        );

        return new PagedResponse<TaskResponseDto>
        {
            Data = items.Select(MapToDto).ToList(), // map domain items to response DTOs
            PageNumber = normalizedPageNumber, // return the actual page number used
            PageSize = normalizedPageSize, // return the actual page size used
            TotalRecords = totalCount // return total number of matching records
        };
    }

    public async Task<TaskResponseDto?> GetTaskAsync(Guid id) // retrieve a single task by id
    {
        var entity = await _taskService.GetTaskByIdAsync(id); // fetch the entity from the service
        return entity is null ? null : MapToDto(entity); // map to DTO or return null when not found
    }

    public async Task<TaskResponseDto> CreateTaskAsync(CreateTaskDto createTaskDto) // create a new task from DTO
    {
        var entity = MapToEntity(createTaskDto); // map the incoming DTO to a domain entity
        var created = await _taskService.CreateTaskAsync(entity); // ask service to create the task
        return MapToDto(created); // map the created entity back to a response DTO
    }

    public async Task<TaskResponseDto?> UpdateTaskAsync(Guid id, UpdateTaskDto updateTaskDto) // update an existing task
    {
        var entity = MapToEntity(updateTaskDto); // map update DTO to an entity carrying new values
        var updated = await _taskService.UpdateTaskAsync(id, entity); // ask service to apply the update
        return updated is null ? null : MapToDto(updated); // return mapped DTO or null if not found
    }

    public Task<bool> DeleteTaskAsync(Guid id) // delete a task by id
    {
        return _taskService.DeleteTaskAsync(id); // delegate deletion to the service and return the result
    }

    public async Task<TaskResponseDto?> UpdateTaskStatusAsync(Guid id, UpdateTaskStatusDto updateTaskStatusDto) // update only the status
    {
        var updated = await _taskService.UpdateTaskStatusAsync(id, updateTaskStatusDto.Status); // call service to change status
        return updated is null ? null : MapToDto(updated); // map result or return null when missing
    }

    private static TaskResponseDto MapToDto(TaskItem task) // helper: map domain entity to response DTO
    {
        return new TaskResponseDto
        {
            Id = task.Id, // copy identifier
            Title = task.Title, // copy title
            Description = task.Description, // copy description
            Status = task.Status, // copy status
            Priority = task.Priority, // copy priority
            DueDate = task.DueDate, // copy due date
            CreatedAt = task.CreatedAt, // copy creation timestamp
            UpdatedAt = task.UpdatedAt, // copy last update timestamp
            Tags = new List<string>(task.Tags) // copy tags into a new list to avoid external mutation
        };
    }

    private static TaskItem MapToEntity(CreateTaskDto dto) // helper: create domain entity from create DTO
    {
        return new TaskItem
        {
            Title = dto.Title?.Trim() ?? string.Empty, // trim title and ensure non-null
            Description = dto.Description, // copy description
            Priority = dto.Priority, // copy priority
            DueDate = dto.DueDate, // copy due date
            Tags = dto.Tags.Select(tag => tag.Trim()).Where(tag => !string.IsNullOrWhiteSpace(tag)).ToList() // normalize tags by trimming and removing empties
        };
    }

    private static TaskItem MapToEntity(UpdateTaskDto dto) // helper: create domain entity from update DTO
    {
        return new TaskItem
        {
            Title = dto.Title?.Trim() ?? string.Empty, // trim title and ensure non-null
            Description = dto.Description, // copy description
            Status = dto.Status, // copy status from DTO
            Priority = dto.Priority, // copy priority
            DueDate = dto.DueDate, // copy due date
            Tags = dto.Tags.Select(tag => tag.Trim()).Where(tag => !string.IsNullOrWhiteSpace(tag)).ToList() // normalize tags
        };
    }

    private static int NormalizePageNumber(int pageNumber) => Math.Max(pageNumber, MinPageNumber); // helper for page number

    private static int NormalizePageSize(int pageSize) => Math.Clamp(pageSize, MinPageSize, MaxPageSize); // helper for page size

    private static bool IsAscending(string sortOrder) => !string.Equals(sortOrder, "desc", StringComparison.OrdinalIgnoreCase); // helper to interpret sort order
}
