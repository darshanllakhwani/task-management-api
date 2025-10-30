using System.ComponentModel.DataAnnotations;
using TaskManagementApi.Features.Tasks.Validators;

namespace TaskManagementApi.Features.Tasks.Models;

public class TaskItem
{
    public Guid Id { get; set; }

    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Description { get; set; }

    public TaskItemStatus Status { get; set; } = TaskItemStatus.Pending;

    public TaskPriority Priority { get; set; } = TaskPriority.Medium;

    [FutureDate(ErrorMessage = "Due date cannot be in the past.")]
    public DateTime? DueDate { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public List<string> Tags { get; set; } = new();
}
