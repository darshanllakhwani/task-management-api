using TaskManagementApi.Features.Tasks.DTOs; // DTOs used by controller actions
using TaskManagementApi.Features.Tasks.Models; // models used for query parameters and enums
using TaskManagementApi.Shared.DTOs; // shared response types like paged response
using TaskManagementApi.Shared.Utilities; // input sanitization helper

namespace TaskManagementApi.Features.Tasks; // controller namespace

/// <summary>
/// HTTP controller that exposes Task Management operations.
/// Use this controller to list, retrieve, create, update, delete, and change the status of tasks.
/// </summary>
/// <remarks>
/// This controller delegates business logic and DTO mapping to <see cref="TaskProvider"/> to keep actions thin.
/// Endpoints provided:
/// - GET /api/tasks : list tasks with paging, filtering and sorting
/// - GET /api/tasks/{id} : get a single task by id
/// - POST /api/tasks : create a new task
/// - PUT /api/tasks/{id} : update an existing task
/// - DELETE /api/tasks/{id} : delete a task
/// - PATCH /api/tasks/{id}/status : update only the status of a task
/// Responses use standard HTTP codes (200,201,204,400,404,500). Model validation and global exception handling are applied.
/// Example: `curl -X GET "https://localhost:5001/api/tasks?pageNumber=1&pageSize=10"`
/// </remarks>
[ApiController] // mark class as API controller to enable automatic model binding and validation
[Route("api/[controller]")] // route pattern: api/tasks
public class TasksController : ControllerBase // base class for MVC API controllers
{
    private readonly ILogger<TasksController> _logger; // logger for diagnostics
    private readonly TaskProvider _taskProvider; // provider to mediate to business layer

    public TasksController(ILogger<TasksController> logger, TaskProvider taskProvider) // constructor gets dependencies
    {
        _logger = logger; // store logger
        _taskProvider = taskProvider; // store provider
    }

    /// <summary>
    /// Retrieve all tasks with pagination, optional filtering and sorting.
    /// </summary>
    /// <param name="pageNumber">Page number (default:1).</param>
    /// <param name="pageSize">Page size (default:10).</param>
    /// <param name="status">Optional filter by task status.</param>
    /// <param name="priority">Optional filter by task priority.</param>
    /// <param name="sortBy">Optional sort field (created, due, priority).</param>
    /// <param name="sortOrder">Sort order ("asc" or "desc").</param>
    /// <returns>200 OK with a paginated list of tasks.</returns>
    [HttpGet] // responds to GET /api/tasks
    [ProducesResponseType(typeof(PagedResponse<TaskResponseDto>), Microsoft.AspNetCore.Http.StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), Microsoft.AspNetCore.Http.StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), Microsoft.AspNetCore.Http.StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<PagedResponse<TaskResponseDto>>> GetTasks(
        [FromQuery] int pageNumber =1, // read pageNumber from query string with a default
        [FromQuery] int pageSize =10, // read pageSize from query string with a default
        [FromQuery] TaskItemStatus? status = null, // optional status filter from query
        [FromQuery] TaskPriority? priority = null, // optional priority filter from query
        [FromQuery] string? sortBy = null, // optional sort field from query
        [FromQuery] string sortOrder = "asc" // sort order default to ascending
    )
    {
        _logger.LogInformation(
            "Fetching tasks page {PageNumber} (size {PageSize}) with sort {SortBy} {SortOrder}", // structured log message
            pageNumber, // value for PageNumber placeholder
            pageSize, // value for PageSize placeholder
            InputSanitization.SanitizeForLogging(sortBy ?? "created"), // sanitize sort field for logging
            InputSanitization.SanitizeForLogging(sortOrder) // sanitize sort order for logging
        );

        var response = await _taskProvider.GetTasksAsync(
            pageNumber, // requested page number
            pageSize, // requested page size
            status, // status filter
            priority, // priority filter
            sortBy, // sort field
            sortOrder // sort direction
        );

        return Ok(response); // return200 with the paged response
    }

    /// <summary>
    /// Retrieve a specific task by its unique identifier.
    /// </summary>
    /// <param name="id">Task identifier (GUID).</param>
    /// <returns>200 OK with task details or404 Not Found when missing.</returns>
    [HttpGet("{id}")] // responds to GET /api/tasks/{id}
    [ProducesResponseType(typeof(TaskResponseDto), Microsoft.AspNetCore.Http.StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), Microsoft.AspNetCore.Http.StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), Microsoft.AspNetCore.Http.StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<TaskResponseDto>> GetTask(Guid id) // id populated from route
    {
        _logger.LogInformation("GetTask called for id {Id}", id);

        var task = await _taskProvider.GetTaskAsync(id); // fetch task via provider
        if (task is null) // if not found
        {
            _logger.LogInformation("Task not found: {Id}", id);
            return NotFound(new ErrorResponse { Message = "Task not found." }); // return404 with error payload
        }

        return Ok(task); // return200 with task DTO
    }

    /// <summary>
    /// Create a new task.
    /// </summary>
    /// <param name="createTaskDto">Task creation payload.</param>
    /// <returns>201 Created with the created task and Location header.</returns>
    [HttpPost] // responds to POST /api/tasks
    [ProducesResponseType(typeof(TaskResponseDto), Microsoft.AspNetCore.Http.StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), Microsoft.AspNetCore.Http.StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), Microsoft.AspNetCore.Http.StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<TaskResponseDto>> CreateTask([FromBody] CreateTaskDto createTaskDto) // body bound DTO
    {
        _logger.LogInformation("CreateTask request: title={Title}, priority={Priority}",
            InputSanitization.SanitizeForLogging(createTaskDto.Title),
            InputSanitization.SanitizeForLogging(createTaskDto.Priority));

        if (!ModelState.IsValid) // if model validation failed
        {
            _logger.LogWarning("CreateTask validation failed: {ModelState}", InputSanitization.SanitizeForLogging(ModelState));
            return BadRequest(ModelState); // return400 with validation details
        }

        var created = await _taskProvider.CreateTaskAsync(createTaskDto); // create via provider

        _logger.LogInformation("Created task {Id}", created.Id);
        return CreatedAtAction(nameof(GetTask), new { id = created.Id }, created); // return201 with Location header pointing to new resource
    }

    /// <summary>
    /// Update an existing task by replacing its writable fields.
    /// </summary>
    /// <param name="id">Task identifier (GUID).</param>
    /// <param name="updateTaskDto">Task update payload.</param>
    /// <returns>200 OK with updated task,404 Not Found when missing, or400 Bad Request for validation errors.</returns>
    [HttpPut("{id}")] // responds to PUT /api/tasks/{id}
    [ProducesResponseType(typeof(TaskResponseDto), Microsoft.AspNetCore.Http.StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), Microsoft.AspNetCore.Http.StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), Microsoft.AspNetCore.Http.StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), Microsoft.AspNetCore.Http.StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<TaskResponseDto>> UpdateTask(Guid id, [FromBody] UpdateTaskDto updateTaskDto) // route id and body DTO
    {
        _logger.LogInformation("UpdateTask request: id={Id}, title={Title}", id, InputSanitization.SanitizeForLogging(updateTaskDto.Title));

        if (!ModelState.IsValid) // validate model state
        {
            _logger.LogWarning("UpdateTask validation failed: {ModelState}", InputSanitization.SanitizeForLogging(ModelState));
            return BadRequest(ModelState); // return400 when invalid
        }

        try
        {
            var updated = await _taskProvider.UpdateTaskAsync(id, updateTaskDto); // ask provider to update

            if (updated is null) // if the task was not found
            {
                _logger.LogInformation("UpdateTask not found: {Id}", id);
                return NotFound(new ErrorResponse { Message = "Task not found." }); // return404
            }

            _logger.LogInformation("UpdateTask successful: {Id}", id);
            return Ok(updated); // return200 with updated resource
        }
        catch (ArgumentException ex) // catch validation errors propagated from service
        {
            _logger.LogWarning(ex, "UpdateTask failed validation for id={Id}", id);
            return BadRequest(new ErrorResponse { Message = ex.Message }); // return400 with message
        }
    }

    /// <summary>
    /// Delete a task by id.
    /// </summary>
    /// <param name="id">Task identifier (GUID).</param>
    /// <returns>204 No Content on success or404 Not Found if missing.</returns>
    [HttpDelete("{id}")] // responds to DELETE /api/tasks/{id}
    [ProducesResponseType(Microsoft.AspNetCore.Http.StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), Microsoft.AspNetCore.Http.StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), Microsoft.AspNetCore.Http.StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DeleteTask(Guid id) // route id parameter
    {
        _logger.LogInformation("DeleteTask request: id={Id}", id);

        var deleted = await _taskProvider.DeleteTaskAsync(id); // ask provider to delete
        if (!deleted) // if nothing was deleted
        {
            _logger.LogInformation("DeleteTask not found: {Id}", id);
            return NotFound(new ErrorResponse { Message = "Task not found." }); // return404
        }

        _logger.LogInformation("DeleteTask successful: {Id}", id);
        return NoContent(); // return204 when deletion successful
    }

    /// <summary>
    /// Update only the status of a task.
    /// </summary>
    /// <param name="id">Task identifier (GUID).</param>
    /// <param name="updateStatusDto">Status update payload.</param>
    /// <returns>200 OK with updated task,404 Not Found when missing, or400 Bad Request for validation errors.</returns>
    [HttpPatch("{id}/status")] // responds to PATCH /api/tasks/{id}/status
    [ProducesResponseType(typeof(TaskResponseDto), Microsoft.AspNetCore.Http.StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), Microsoft.AspNetCore.Http.StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), Microsoft.AspNetCore.Http.StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), Microsoft.AspNetCore.Http.StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<TaskResponseDto>> UpdateTaskStatus(
        Guid id, // route id
        [FromBody] UpdateTaskStatusDto updateStatusDto // body with new status
    )
    {
        _logger.LogInformation("UpdateTaskStatus request: id={Id}, status={Status}", id, InputSanitization.SanitizeForLogging(updateStatusDto.Status));

        if (!ModelState.IsValid) // validate incoming model
        {
            _logger.LogWarning("UpdateTaskStatus validation failed: {ModelState}", InputSanitization.SanitizeForLogging(ModelState));
            return BadRequest(ModelState); // return400 on validation failure
        }

        try
        {
            var updated = await _taskProvider.UpdateTaskStatusAsync(id, updateStatusDto); // update status via provider
            if (updated is null) // if no task found
            {
                _logger.LogInformation("UpdateTaskStatus not found: {Id}", id);
                return NotFound(new ErrorResponse { Message = "Task not found." }); // return404
            }

            _logger.LogInformation("UpdateTaskStatus successful: {Id}", id);
            return Ok(updated); // return200 with updated task
        }
        catch (ArgumentException ex) // handle possible validation errors
        {
            _logger.LogWarning(ex, "UpdateTaskStatus failed validation for id={Id}", id);
            return BadRequest(new ErrorResponse { Message = ex.Message }); // return400 with message
        }
    }
}
