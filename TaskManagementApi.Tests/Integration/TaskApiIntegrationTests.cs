using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using TaskManagementApi.Features.Tasks.DTOs;
using TaskManagementApi.Features.Tasks.Models;
using TaskManagementApi.Shared.DTOs;
using Xunit;

namespace TaskManagementApi.Tests.Integration;

public class TaskApiIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public TaskApiIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task GetTasks_ReturnsSeededData()
    {
        var client = _factory
            .WithWebHostBuilder(builder => builder.UseEnvironment("Development"))
            .CreateClient();

        var result = await client.GetFromJsonAsync<PagedResponse<TaskResponseDto>>("/api/tasks");

        Assert.NotNull(result);
        Assert.True(result!.TotalRecords >= 2);
        Assert.NotEmpty(result.Data);
    }

    [Fact]
    public async Task Create_Get_Update_Patch_Delete_FullFlow()
    {
        var client = _factory.WithWebHostBuilder(builder => builder.UseEnvironment("Development")).CreateClient();

        // Create
        var createDto = new CreateTaskDto
        {
            Title = "Integration Create Task",
            Description = "Created by integration test",
            Priority = TaskPriority.Medium,
            DueDate = DateTime.UtcNow.AddDays(2),
            Tags = new List<string> { "integration", "api" }
        };

        var createResponse = await client.PostAsJsonAsync("/api/tasks", createDto);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var created = await createResponse.Content.ReadFromJsonAsync<TaskResponseDto>();
        Assert.NotNull(created);
        Assert.Equal(createDto.Title, created!.Title);

        var id = created.Id;

        // Get by id
        var getResponse = await client.GetAsync($"/api/tasks/{id}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var fetched = await getResponse.Content.ReadFromJsonAsync<TaskResponseDto>();
        Assert.NotNull(fetched);
        Assert.Equal(id, fetched!.Id);

        // Update
        var updateDto = new UpdateTaskDto
        {
            Title = "Integration Updated",
            Description = "Updated by integration test",
            Priority = TaskPriority.High,
            Status = TaskItemStatus.InProgress,
            DueDate = DateTime.UtcNow.AddDays(5),
            Tags = new List<string> { "updated" }
        };

        var updateResponse = await client.PutAsJsonAsync($"/api/tasks/{id}", updateDto);
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<TaskResponseDto>();
        Assert.NotNull(updated);
        Assert.Equal(updateDto.Title, updated!.Title);
        Assert.Equal(TaskItemStatus.InProgress, updated.Status);
        Assert.Equal(TaskPriority.High, updated.Priority);

        // Patch status
        var patchDto = new UpdateTaskStatusDto { Status = TaskItemStatus.Completed };
        var patchResponse = await client.PatchAsJsonAsync($"/api/tasks/{id}/status", patchDto);
        Assert.Equal(HttpStatusCode.OK, patchResponse.StatusCode);
        var patched = await patchResponse.Content.ReadFromJsonAsync<TaskResponseDto>();
        Assert.NotNull(patched);
        Assert.Equal(TaskItemStatus.Completed, patched!.Status);

        // Delete
        var deleteResponse = await client.DeleteAsync($"/api/tasks/{id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        // Verify not found
        var getAfterDelete = await client.GetAsync($"/api/tasks/{id}");
        Assert.Equal(HttpStatusCode.NotFound, getAfterDelete.StatusCode);
    }

    [Fact]
    public async Task Create_WithPastDueDate_ReturnsBadRequest()
    {
        var client = _factory.WithWebHostBuilder(builder => builder.UseEnvironment("Development")).CreateClient();

        var createDto = new CreateTaskDto
        {
            Title = "Past Due",
            Description = "Should be rejected",
            Priority = TaskPriority.Low,
            DueDate = DateTime.UtcNow.AddDays(-1),
            Tags = new List<string>()
        };

        var response = await client.PostAsJsonAsync("/api/tasks", createDto);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var raw = await response.Content.ReadAsStringAsync();
        Assert.False(string.IsNullOrWhiteSpace(raw), "Response body was empty when expected validation details.");

        // Try to parse structured error if present
        ErrorResponse? error = null;
        try
        {
            error = JsonSerializer.Deserialize<ErrorResponse>(raw, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch
        {
            // ignore parse errors - we'll still assert on raw text
        }

        if (error?.ValidationErrors != null)
        {
            var combined = string.Join("; ", error.ValidationErrors.SelectMany(kv => kv.Value));
            Assert.Contains("Due date", combined, StringComparison.OrdinalIgnoreCase);
        }
        else
        {
            // Fallback: assert raw response contains the expected phrase
            Assert.Contains("Due date", raw, StringComparison.OrdinalIgnoreCase);
        }
    }
}
