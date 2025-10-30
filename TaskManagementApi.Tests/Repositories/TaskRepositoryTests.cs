using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using TaskManagementApi.Features.Tasks;
using TaskManagementApi.Features.Tasks.Models;
using TaskManagementApi.Shared.Database;
using Xunit;

namespace TaskManagementApi.Tests.Repositories;

public class TaskRepositoryTests
{
    [Fact]
    public async Task GetTasksAsync_FiltersAndSortsCorrectly()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<TaskManagementContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using var context = new TaskManagementContext(options);
        var repository = new TaskRepository(context);
        var now = DateTime.UtcNow;

        context.Tasks.AddRange(
            new TaskItem
            {
                Id = Guid.NewGuid(),
                Title = "Old Completed",
                Status = TaskItemStatus.Completed,
                Priority = TaskPriority.High,
                DueDate = now.AddDays(1),
                CreatedAt = now.AddDays(-5),
                UpdatedAt = now.AddDays(-5),
                Tags = new List<string> { "ops" }
            },
            new TaskItem
            {
                Id = Guid.NewGuid(),
                Title = "Pending",
                Status = TaskItemStatus.Pending,
                Priority = TaskPriority.Low,
                DueDate = now.AddDays(5),
                CreatedAt = now.AddDays(-3),
                UpdatedAt = now.AddDays(-3),
                Tags = new List<string> { "dev" }
            },
            new TaskItem
            {
                Id = Guid.NewGuid(),
                Title = "New Completed",
                Status = TaskItemStatus.Completed,
                Priority = TaskPriority.High,
                DueDate = now,
                CreatedAt = now.AddDays(-1),
                UpdatedAt = now.AddDays(-1),
                Tags = new List<string> { "ops" }
            }
        );

        await context.SaveChangesAsync();

        // Act
        var (items, total) = await repository.GetTasksAsync(
            pageNumber: 1,
            pageSize: 10,
            status: TaskItemStatus.Completed,
            priority: TaskPriority.High,
            sortBy: "due",
            ascending: true
        );

        // Assert
        Assert.Equal(2, total);
        Assert.Collection(
            items,
            first =>
            {
                Assert.Equal("New Completed", first.Title);
                Assert.Equal(now, first.DueDate);
            },
            second =>
            {
                Assert.Equal("Old Completed", second.Title);
                Assert.Equal(now.AddDays(1), second.DueDate);
            }
        );
    }

    [Fact]
    public async Task CreateTaskAsync_PersistsEntityAndSetsTimestamps()
    {
        var options = new DbContextOptionsBuilder<TaskManagementContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using var context = new TaskManagementContext(options);
        var repository = new TaskRepository(context);

        var now = DateTime.UtcNow;
        var task = new TaskItem
        {
            Title = "Create Test",
            Description = "Created in test",
            Priority = TaskPriority.Medium,
            DueDate = now.AddDays(3),
            Tags = new List<string> { "unit" }
        };

        // Act
        var created = await repository.CreateTaskAsync(task);

        // Assert
        Assert.NotEqual(Guid.Empty, created.Id);
        Assert.Equal(task.Title, created.Title);
        Assert.Equal(task.Description, created.Description);
        Assert.Equal(task.Priority, created.Priority);
        Assert.True(created.CreatedAt <= DateTime.UtcNow && created.UpdatedAt <= DateTime.UtcNow);

        // Ensure it is in the context
        var fromDb = await context.Tasks.FindAsync(created.Id);
        Assert.NotNull(fromDb);
    }

    [Fact]
    public async Task GetTaskByIdAsync_ReturnsEntityWhenExists()
    {
        var options = new DbContextOptionsBuilder<TaskManagementContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using var context = new TaskManagementContext(options);
        var repository = new TaskRepository(context);

        var task = new TaskItem
        {
            Id = Guid.NewGuid(),
            Title = "Find Me",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        context.Tasks.Add(task);
        await context.SaveChangesAsync();

        var result = await repository.GetTaskByIdAsync(task.Id);
        Assert.NotNull(result);
        Assert.Equal(task.Id, result!.Id);
    }

    [Fact]
    public async Task UpdateTaskAsync_UpdatesExistingEntity()
    {
        var options = new DbContextOptionsBuilder<TaskManagementContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using var context = new TaskManagementContext(options);
        var repository = new TaskRepository(context);

        var task = new TaskItem
        {
            Id = Guid.NewGuid(),
            Title = "Original",
            Description = "First",
            Priority = TaskPriority.Low,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            Tags = new List<string> { "initial" }
        };

        context.Tasks.Add(task);
        await context.SaveChangesAsync();

        // Modify
        task.Title = "Updated";
        task.Description = "Second";
        task.Priority = TaskPriority.High;
        task.Status = TaskItemStatus.InProgress;
        task.Tags = new List<string> { "refined" };

        var updated = await repository.UpdateTaskAsync(task);

        Assert.NotNull(updated);
        Assert.Equal("Updated", updated!.Title);
        Assert.Equal(TaskItemStatus.InProgress, updated.Status);
        Assert.Equal(TaskPriority.High, updated.Priority);
        Assert.Equal("Second", updated.Description);
        Assert.Contains("refined", updated.Tags);
        Assert.True(updated.UpdatedAt >= updated.CreatedAt);
    }

    [Fact]
    public async Task DeleteTaskAsync_RemovesExistingEntity()
    {
        var options = new DbContextOptionsBuilder<TaskManagementContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using var context = new TaskManagementContext(options);
        var repository = new TaskRepository(context);

        var task = new TaskItem
        {
            Id = Guid.NewGuid(),
            Title = "To Delete",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        context.Tasks.Add(task);
        await context.SaveChangesAsync();

        // Act
        var deleted = await repository.DeleteTaskAsync(task.Id);

        // Assert
        Assert.True(deleted);
        Assert.Empty(await context.Tasks.ToListAsync());
    }
}
