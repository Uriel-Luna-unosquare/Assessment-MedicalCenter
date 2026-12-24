using System.IO;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MedicalCenter.Api.Data;
using MedicalCenter.Api.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;

namespace MedicalCenter.IntegrationTests;

public class BookingFlowTests : IClassFixture<MedicalCenterFactory>
{
    private readonly MedicalCenterFactory _factory;

    public BookingFlowTests(MedicalCenterFactory factory)
    {
        _factory = factory;
    }

    private async Task<(HttpClient Client, string CookieHeader)> CreateAuthenticatedClientAsync(int patientId, string email, string password)
    {
        var client = _factory.CreateClient();

        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        loginResponse.EnsureSuccessStatusCode();

        var cookieHeader = loginResponse.Headers.GetValues("Set-Cookie").FirstOrDefault() ?? "";
        var authCookie = ExtractCookieValue(cookieHeader, "MedicalCenter.Auth");

        var csrfResponse = await client.GetAsync("/api/auth/csrf");
        csrfResponse.EnsureSuccessStatusCode();
        using var csrfDocument = JsonDocument.Parse(await csrfResponse.Content.ReadAsStringAsync());
        var csrfToken = csrfDocument.RootElement.GetProperty("token").GetString()
            ?? throw new InvalidOperationException("Missing CSRF token.");
        var antiforgeryCookie = ExtractCookieValue(
            string.Join("; ", csrfResponse.Headers.GetValues("Set-Cookie")),
            "MedicalCenter.Antiforgery");

        client.DefaultRequestHeaders.Remove("Cookie");
        client.DefaultRequestHeaders.Add("Cookie", $"MedicalCenter.Auth={authCookie}; MedicalCenter.Antiforgery={antiforgeryCookie}");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrfToken);

        return (client, authCookie);
    }

    private static string ExtractCookieValue(string cookieHeader, string cookieName)
    {
        var parts = cookieHeader.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var part in parts)
        {
            var kv = part.Split('=', 2);
            if (kv.Length == 2 && kv[0] == cookieName)
                return kv[1];
        }
        return "";
    }

    private static async Task<JsonElement> ReadProblemDetailsAsync(HttpResponseMessage response)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.TryGetProperty("type", out _));
        Assert.True(body.TryGetProperty("title", out _));
        Assert.True(body.TryGetProperty("status", out var status));
        Assert.Equal((int)response.StatusCode, status.GetInt32());
        return body;
    }

    [Fact]
    public async Task Booking_SlotNoLongerAppearsInSearch()
    {
        await EnsureSeededAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");

        var searchResponse = await client.GetAsync("/api/slots?page=1&pageSize=5");
        searchResponse.EnsureSuccessStatusCode();
        var searchResult = await searchResponse.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        Assert.NotNull(searchResult);
        Assert.True(searchResult.Slots.Count > 0, "No slots available for booking");

        var slotId = searchResult.Slots[0].Id;

        var bookResponse = await client.PostAsJsonAsync("/api/appointments", new BookRequest(slotId));
        bookResponse.EnsureSuccessStatusCode();

        var afterBooking = await client.GetAsync("/api/slots?page=1&pageSize=100");
        afterBooking.EnsureSuccessStatusCode();
        var afterResult = await afterBooking.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        Assert.NotNull(afterResult);
        Assert.DoesNotContain(afterResult!.Slots, s => s.Id == slotId);
    }

    [Fact]
    public async Task Search_Default_ReturnsOnlyUnbookedSlots()
    {
        await EnsureSeededAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");

        var response = await client.GetAsync("/api/slots?page=1&pageSize=20");
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        Assert.NotNull(result);
        Assert.All(result!.Slots, s => Assert.False(s.IsBooked));
    }

    [Fact]
    public async Task Search_OtherUsersBookedSlotsAreHidden()
    {
        await EnsureSeededAsync();

        var (mariaClient, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");
        var mariaSearch = await mariaClient.GetAsync("/api/slots?page=1&pageSize=5");
        var mariaResult = await mariaSearch.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        var slotId = mariaResult!.Slots[0].Id;

        var mariaBookResponse = await mariaClient.PostAsJsonAsync("/api/appointments", new BookRequest(slotId));
        mariaBookResponse.EnsureSuccessStatusCode();

        var (luisClient, _) = await CreateAuthenticatedClientAsync(2, "luis@example.com", "Password123!");
        var luisSearch = await luisClient.GetAsync("/api/slots?page=1&pageSize=20");
        luisSearch.EnsureSuccessStatusCode();
        var luisResult = await luisSearch.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        Assert.NotNull(luisResult);
        Assert.DoesNotContain(luisResult.Slots, s => s.Id == slotId);
    }

    [Fact]
    public async Task Search_Pagination_ReturnsDistinctPages()
    {
        await EnsureSeededAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");

        var firstResponse = await client.GetAsync("/api/slots?page=1&pageSize=2");
        firstResponse.EnsureSuccessStatusCode();
        var first = await firstResponse.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        Assert.NotNull(first);
        Assert.Equal(2, first!.Slots.Count);
        Assert.True(first.TotalCount > 2, "Expected enough slots for multiple pages.");
        Assert.Equal(1, first.Page);
        Assert.Equal(2, first.PageSize);

        var secondResponse = await client.GetAsync("/api/slots?page=2&pageSize=2");
        secondResponse.EnsureSuccessStatusCode();
        var second = await secondResponse.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        Assert.NotNull(second);
        Assert.Equal(2, second!.Slots.Count);
        Assert.Equal(2, second.Page);
        Assert.Equal(first.TotalCount, second.TotalCount);
        Assert.DoesNotContain(second.Slots, s => first.Slots.Any(f => f.Id == s.Id));
    }

    [Fact]
    public async Task Search_LastPage_ReturnsRemainingItems()
    {
        await EnsureSeededAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");

        const int pageSize = 3;
        var firstResponse = await client.GetAsync($"/api/slots?page=1&pageSize={pageSize}");
        firstResponse.EnsureSuccessStatusCode();
        var first = await firstResponse.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        Assert.NotNull(first);
        Assert.True(first!.TotalCount > pageSize, "Expected enough slots for a last page.");

        var lastPage = (int)Math.Ceiling(first.TotalCount / (double)pageSize);
        var lastResponse = await client.GetAsync($"/api/slots?page={lastPage}&pageSize={pageSize}");
        lastResponse.EnsureSuccessStatusCode();
        var last = await lastResponse.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        Assert.NotNull(last);
        Assert.Equal(lastPage, last!.Page);
        Assert.Equal(first.TotalCount - (lastPage - 1) * pageSize, last.Slots.Count);
        Assert.True(last.Slots.Count <= pageSize);
    }

    [Fact]
    public async Task Search_PageBeyondLast_ReturnsEmptyWithStableTotal()
    {
        await EnsureSeededAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");

        const int pageSize = 5;
        var firstResponse = await client.GetAsync($"/api/slots?page=1&pageSize={pageSize}");
        firstResponse.EnsureSuccessStatusCode();
        var first = await firstResponse.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        Assert.NotNull(first);
        Assert.True(first!.TotalCount > pageSize, "Expected enough slots for pagination.");

        var lastPage = (int)Math.Ceiling(first.TotalCount / (double)pageSize);
        var beyondResponse = await client.GetAsync($"/api/slots?page={lastPage + 1}&pageSize={pageSize}");
        beyondResponse.EnsureSuccessStatusCode();
        var beyond = await beyondResponse.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        Assert.NotNull(beyond);
        Assert.Empty(beyond!.Slots);
        Assert.Equal(first.TotalCount, beyond.TotalCount);
        Assert.Equal(lastPage + 1, beyond.Page);
        Assert.Equal(pageSize, beyond.PageSize);
    }

    [Fact]
    public async Task Search_LargePageSize_IsHonoredUpTo100()
    {
        await EnsureSeededAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");

        var response = await client.GetAsync("/api/slots?page=1&pageSize=100");
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        Assert.NotNull(result);
        Assert.Equal(100, result!.PageSize);
        Assert.True(result.TotalCount > 100, "Expected more than 100 slots to test the server-side cap.");
        Assert.Equal(100, result.Slots.Count);
    }

    [Fact]
    public async Task Search_MalformedFilters_ClampPagingAndIgnoreInvalidValues()
    {
        await EnsureSeededAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");

        var invalidResponse = await client.GetAsync("/api/slots?specialtyId=not-a-number&specialistId=also-not-a-number&date=not-a-date&page=1&pageSize=5");
        invalidResponse.EnsureSuccessStatusCode();
        var invalid = await invalidResponse.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        Assert.NotNull(invalid);
        Assert.Equal(5, invalid!.PageSize);
        Assert.True(invalid.Slots.Count > 0);

        var clampedResponse = await client.GetAsync("/api/slots?page=0&pageSize=0");
        clampedResponse.EnsureSuccessStatusCode();
        var clamped = await clampedResponse.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        Assert.NotNull(clamped);
        Assert.Equal(1, clamped!.Page);
        Assert.Equal(20, clamped.PageSize);

        var cappedResponse = await client.GetAsync("/api/slots?page=-3&pageSize=500");
        cappedResponse.EnsureSuccessStatusCode();
        var capped = await cappedResponse.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        Assert.NotNull(capped);
        Assert.Equal(1, capped!.Page);
        Assert.Equal(20, capped.PageSize);
    }

    [Fact]
    public async Task Search_ExcludesPastSlots()
    {
        await EnsureSeededAsync();
        var pastSlot = new Slot { SpecialistId = 1, StartUtc = DateTime.UtcNow.AddHours(-1), IsBooked = false };
        int pastId;
        using (var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                   .UseSqlite($"Data Source={_factory.DbPath}").Options))
        {
            db.Slots.Add(pastSlot);
            await db.SaveChangesAsync();
            pastId = pastSlot.Id;
        }

        try
        {
            var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");
            var response = await client.GetAsync("/api/slots?page=1&pageSize=100");
            response.EnsureSuccessStatusCode();
            var result = await response.Content.ReadFromJsonAsync<SlotsSearchResponse>();
            Assert.NotNull(result);
            Assert.DoesNotContain(result!.Slots, s => s.Id == pastId);
        }
        finally
        {
            await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite($"Data Source={_factory.DbPath}").Options);
            await db.Slots.Where(s => s.Id == pastId).ExecuteDeleteAsync();
        }
    }

    [Fact]
    public async Task Book_PastSlot_Returns409ProblemDetails()
    {
        await EnsureSeededAsync();
        var pastSlot = new Slot { SpecialistId = 1, StartUtc = DateTime.UtcNow.AddHours(-1), IsBooked = false };
        int pastId;
        using (var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                   .UseSqlite($"Data Source={_factory.DbPath}").Options))
        {
            db.Slots.Add(pastSlot);
            await db.SaveChangesAsync();
            pastId = pastSlot.Id;
        }

        try
        {
            var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");
            var response = await client.PostAsJsonAsync("/api/appointments", new BookRequest(pastId));

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            var problem = await ReadProblemDetailsAsync(response);
            Assert.Equal("Conflict", problem.GetProperty("title").GetString());
            Assert.Equal("Slot is no longer available.", problem.GetProperty("detail").GetString());
            Assert.Equal("https://medical-center.example/errors/SlotUnavailable", problem.GetProperty("type").GetString());
        }
        finally
        {
            await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite($"Data Source={_factory.DbPath}").Options);
            await db.Slots.Where(s => s.Id == pastId).ExecuteDeleteAsync();
        }
    }

    [Fact]
    public async Task UnknownRoute_Returns404ProblemDetails()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await ReadProblemDetailsAsync(response);
        Assert.Equal("Not Found", problem.GetProperty("title").GetString());
        Assert.Equal("The requested resource was not found.", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task OpenApi_Document_IsGeneratedFromControllers()
    {
        using var client = _factory.CreateClient();
        var response = await client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.Equal("3.1.1", root.GetProperty("openapi").GetString());

        var paths = root.GetProperty("paths");
        foreach (var path in new[]
        {
            "/api/auth/login",
            "/api/auth/logout",
            "/api/auth/me",
            "/api/auth/csrf",
            "/api/slots",
            "/api/slots/specialties",
            "/api/slots/specialists",
            "/api/appointments",
            "/api/appointments/{appointmentId}",
            "/api/appointments/dashboard"
        })
        {
            Assert.True(paths.TryGetProperty(path, out _), path);
        }

        var schemas = root.GetProperty("components").GetProperty("schemas");
        Assert.True(schemas.TryGetProperty("AppointmentDto", out _));
        Assert.True(schemas.TryGetProperty("SlotsSearchResponse", out _));
        Assert.True(schemas.TryGetProperty("ProblemDetails", out _));

        var securitySchemes = root.GetProperty("components").GetProperty("securitySchemes");
        Assert.True(securitySchemes.TryGetProperty("cookie", out _));

        Assert.True(paths.GetProperty("/api/slots").GetProperty("get").TryGetProperty("security", out _));
        Assert.True(paths.GetProperty("/api/auth/me").GetProperty("get").TryGetProperty("security", out _));
        Assert.False(paths.GetProperty("/api/auth/login").GetProperty("post").TryGetProperty("security", out _));
    }

    [Fact]
    public async Task AlreadyBooked_BookingSameSlot_Returns409()
    {
        await EnsureSeededAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");

        var searchResponse = await client.GetAsync("/api/slots?page=1&pageSize=5");
        var searchResult = await searchResponse.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        var slotId = searchResult!.Slots[0].Id;

        await client.PostAsJsonAsync("/api/appointments", new BookRequest(slotId));

        var bookResponse = await client.PostAsJsonAsync("/api/appointments", new BookRequest(slotId));
        Assert.Equal(HttpStatusCode.Conflict, bookResponse.StatusCode);
        var problem = await ReadProblemDetailsAsync(bookResponse);
        Assert.Equal("Conflict", problem.GetProperty("title").GetString());
        Assert.Equal("Slot is no longer available.", problem.GetProperty("detail").GetString());
        Assert.Equal("https://medical-center.example/errors/SlotUnavailable", problem.GetProperty("type").GetString());
    }

    [Fact]
    public async Task Book_NonExistentSlot_Returns404ProblemDetails()
    {
        await EnsureSeededAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");

        var response = await client.PostAsJsonAsync("/api/appointments", new BookRequest(999999));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await ReadProblemDetailsAsync(response);
        Assert.Equal("Resource not found", problem.GetProperty("title").GetString());
        Assert.Equal("Slot not found.", problem.GetProperty("detail").GetString());
        Assert.Equal("https://medical-center.example/errors/SlotNotFound", problem.GetProperty("type").GetString());
    }

    [Fact]
    public async Task Cancel_NonExistentAppointment_Returns404ProblemDetails()
    {
        await EnsureSeededAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");

        var response = await client.DeleteAsync("/api/appointments/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await ReadProblemDetailsAsync(response);
        Assert.Equal("Resource not found", problem.GetProperty("title").GetString());
        Assert.Equal("Appointment not found.", problem.GetProperty("detail").GetString());
        Assert.Equal("https://medical-center.example/errors/AppointmentNotFound", problem.GetProperty("type").GetString());
    }

    [Fact]
    public async Task Cancel_MalformedAppointmentId_Returns404ProblemDetails()
    {
        await EnsureSeededAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");

        var response = await client.DeleteAsync("/api/appointments/not-a-number");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await ReadProblemDetailsAsync(response);
        Assert.Equal("Not Found", problem.GetProperty("title").GetString());
        Assert.Equal("The requested resource was not found.", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Login_InvalidCredentials_ReturnsProblemDetails()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("maria@example.com", "wrong-password"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var problem = await ReadProblemDetailsAsync(response);
        Assert.Equal("Invalid credentials", problem.GetProperty("title").GetString());
        Assert.Equal("The email or password is incorrect.", problem.GetProperty("detail").GetString());
        Assert.Equal("https://medical-center.example/errors/invalid-credentials", problem.GetProperty("type").GetString());
    }

    [Fact]
    public async Task Book_WithoutAntiforgeryToken_Returns400ProblemDetails()
    {
        await EnsureSeededAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");

        var searchResponse = await client.GetAsync("/api/slots?page=1&pageSize=5");
        searchResponse.EnsureSuccessStatusCode();
        var searchResult = await searchResponse.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        var slotId = searchResult!.Slots[0].Id;

        var response = await client.PostAsJsonAsync("/api/appointments", new BookRequest(slotId));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await ReadProblemDetailsAsync(response);
        Assert.Equal("Invalid antiforgery token", problem.GetProperty("title").GetString());
        Assert.Equal("https://medical-center.example/errors/invalid-antiforgery-token", problem.GetProperty("type").GetString());
    }

    [Fact]
    public async Task ProtectedEndpoints_WithoutCookie_Return401ProblemDetails()
    {
        using var client = _factory.CreateClient();
        var requests = new (HttpMethod Method, string Path)[]
        {
            (HttpMethod.Get, "/api/slots"),
            (HttpMethod.Get, "/api/slots/specialties"),
            (HttpMethod.Get, "/api/slots/specialists"),
            (HttpMethod.Get, "/api/appointments/dashboard"),
            (HttpMethod.Delete, "/api/appointments/1"),
            (HttpMethod.Post, "/api/appointments"),
            (HttpMethod.Get, "/api/auth/me")
        };

        foreach (var (method, path) in requests)
        {
            using var request = new HttpRequestMessage(method, path);
            if (method == HttpMethod.Post)
                request.Content = JsonContent.Create(new { slotId = 1 });

            using var response = await client.SendAsync(request);
            Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, $"Expected 401 for {path}.");
            var problem = await ReadProblemDetailsAsync(response);
            Assert.Equal(401, problem.GetProperty("status").GetInt32());
            Assert.Equal("Unauthorized", problem.GetProperty("title").GetString());
            Assert.Equal("Authentication is required.", problem.GetProperty("detail").GetString());
            Assert.Equal("https://medical-center.example/errors/unauthorized", problem.GetProperty("type").GetString());
        }
    }

    [Fact]
    public async Task Cancellation_AfterCancelling_SlotReappearsInSearch()
    {
        await EnsureSeededAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");

        var searchResponse = await client.GetAsync("/api/slots?page=1&pageSize=5");
        var searchResult = await searchResponse.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        var slotId = searchResult!.Slots[0].Id;

        var bookResponse = await client.PostAsJsonAsync("/api/appointments", new BookRequest(slotId));
        bookResponse.EnsureSuccessStatusCode();
        var appointment = await bookResponse.Content.ReadFromJsonAsync<AppointmentDto>();

        var cancelResponse = await client.DeleteAsync($"/api/appointments/{appointment!.Id}");
        cancelResponse.EnsureSuccessStatusCode();

        var searchAfterCancel = await client.GetAsync($"/api/slots?page=1&pageSize=5");
        var resultAfter = await searchAfterCancel.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        Assert.Contains(resultAfter!.Slots, s => s.Id == slotId);
    }

    [Fact]
    public async Task Booking_RebookAfterCancellation_Succeeds()
    {
        await EnsureSeededAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");

        var searchResponse = await client.GetAsync("/api/slots?page=1&pageSize=5");
        searchResponse.EnsureSuccessStatusCode();
        var searchResult = await searchResponse.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        var slotId = searchResult!.Slots[0].Id;

        var firstBooking = await client.PostAsJsonAsync("/api/appointments", new BookRequest(slotId));
        firstBooking.EnsureSuccessStatusCode();
        var firstAppointment = await firstBooking.Content.ReadFromJsonAsync<AppointmentDto>();

        var cancelResponse = await client.DeleteAsync($"/api/appointments/{firstAppointment!.Id}");
        cancelResponse.EnsureSuccessStatusCode();

        var rebookResponse = await client.PostAsJsonAsync("/api/appointments", new BookRequest(slotId));
        Assert.Equal(HttpStatusCode.Created, rebookResponse.StatusCode);
        var renewedAppointment = await rebookResponse.Content.ReadFromJsonAsync<AppointmentDto>();
        Assert.NotEqual(firstAppointment.Id, renewedAppointment!.Id);

        var dashboardResponse = await client.GetAsync("/api/appointments/dashboard");
        dashboardResponse.EnsureSuccessStatusCode();
        var dashboard = await dashboardResponse.Content.ReadFromJsonAsync<DashboardResponse>();

        Assert.Contains(dashboard!.Upcoming, a => a.Id == renewedAppointment.Id);
        var cancelled = dashboard.Cancelled.Single(a => a.Id == firstAppointment.Id);
        Assert.Equal("Cancelled", cancelled.State);
        Assert.NotNull(cancelled.CancelledAt);
    }

    [Fact]
    public async Task Ownership_PatientCancelsAnotherPatientsAppointment_Returns403()
    {
        await EnsureSeededAsync();
        var (client1, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");
        var searchResponse = await client1.GetAsync("/api/slots?page=1&pageSize=5");
        var searchResult = await searchResponse.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        var slotId = searchResult!.Slots[0].Id;

        var bookResponse = await client1.PostAsJsonAsync("/api/appointments", new BookRequest(slotId));
        var appointment = await bookResponse.Content.ReadFromJsonAsync<AppointmentDto>();

        var (client2, _) = await CreateAuthenticatedClientAsync(2, "luis@example.com", "Password123!");

        var cancelResponse = await client2.DeleteAsync($"/api/appointments/{appointment!.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, cancelResponse.StatusCode);
        var problem = await ReadProblemDetailsAsync(cancelResponse);
        Assert.Equal("Forbidden", problem.GetProperty("title").GetString());
        Assert.Equal("You can only cancel your own appointments.", problem.GetProperty("detail").GetString());
        Assert.Equal("https://medical-center.example/errors/NotOwner", problem.GetProperty("type").GetString());
    }

    [Fact]
    public async Task Search_CombinedSpecialtyAndDateFilter_ReturnsMatchingSlots()
    {
        await EnsureSeededAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");

        var specialtiesResponse = await client.GetAsync("/api/slots/specialties");
        var specialties = await specialtiesResponse.Content.ReadFromJsonAsync<List<SpecialtyDto>>();
        var specialty = specialties!.First();
        var specialtyId = specialty.Id;

        var tomorrow = DateTime.UtcNow.AddDays(1).ToString("yyyy-MM-dd");

        var response = await client.GetAsync($"/api/slots?specialtyId={specialtyId}&date={tomorrow}&page=1&pageSize=20");
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<SlotsSearchResponse>();

        Assert.NotNull(result);
        Assert.True(result.TotalCount > 0, "Expected matching slots for the combined filter.");
        Assert.NotEmpty(result.Slots);
        foreach (var slot in result.Slots)
        {
            var slotDate = DateTime.Parse(slot.StartUtc).ToString("yyyy-MM-dd");
            Assert.Equal(tomorrow, slotDate);
            Assert.Equal(specialty.Name, slot.SpecialtyName);
        }

        var unfilteredResponse = await client.GetAsync($"/api/slots?date={tomorrow}&page=1&pageSize=100");
        unfilteredResponse.EnsureSuccessStatusCode();
        var unfiltered = await unfilteredResponse.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        Assert.NotNull(unfiltered);
        var unfilteredIds = unfiltered!.Slots.Select(s => s.Id).ToHashSet();
        Assert.All(result.Slots, slot => Assert.Contains(slot.Id, unfilteredIds));
        Assert.True(result.TotalCount <= unfiltered.TotalCount);
    }

    [Fact]
    public async Task Dashboard_AfterBooking_CanSeeAppointment()
    {
        await EnsureSeededAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");

        var searchResponse = await client.GetAsync("/api/slots?page=1&pageSize=5");
        var searchResult = await searchResponse.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        var slotId = searchResult!.Slots[0].Id;

        await client.PostAsJsonAsync("/api/appointments", new BookRequest(slotId));

        var dashboardResponse = await client.GetAsync("/api/appointments/dashboard");
        dashboardResponse.EnsureSuccessStatusCode();
        var dashboard = await dashboardResponse.Content.ReadFromJsonAsync<DashboardResponse>();
        Assert.NotNull(dashboard);
        Assert.True(dashboard!.Upcoming.Count > 0);
    }

    [Fact]
    public async Task Dashboard_AfterCancelling_AppointmentMovesToCancelled()
    {
        await EnsureSeededAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");

        var searchResponse = await client.GetAsync("/api/slots?page=1&pageSize=5");
        var searchResult = await searchResponse.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        var slotId = searchResult!.Slots[0].Id;

        var bookResponse = await client.PostAsJsonAsync("/api/appointments", new BookRequest(slotId));
        var appointment = await bookResponse.Content.ReadFromJsonAsync<AppointmentDto>();

        await client.DeleteAsync($"/api/appointments/{appointment!.Id}");

        var dashboardResponse = await client.GetAsync("/api/appointments/dashboard");
        var dashboard = await dashboardResponse.Content.ReadFromJsonAsync<DashboardResponse>();
        Assert.NotNull(dashboard);
        Assert.True(dashboard!.Cancelled.Count > 0);
        Assert.DoesNotContain(dashboard.Upcoming, a => a.Id == appointment.Id);
    }

    private async Task EnsureSeededAsync()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={_factory.DbPath}")
            .Options;
        await using var db = new AppDbContext(options);
        await db.Database.MigrateAsync();
        await SeedData.SeedAsync(db);

        await db.CancelledAppointments.ExecuteDeleteAsync();
        await db.Appointments.ExecuteDeleteAsync();
        await db.Slots.ExecuteUpdateAsync(setters => setters.SetProperty(slot => slot.IsBooked, false));
    }
}

public record LoginRequest(string Email, string Password);
public record BookRequest(int SlotId);
public record AppointmentDto(int Id, int SlotId, string StartUtc, string SpecialistName, string SpecialtyName, string State, string BookedAt, string? CancelledAt);
public record SlotsSearchResponse(List<SlotDto> Slots, int TotalCount, int Page, int PageSize);
public record SlotDto(int Id, int SpecialistId, string SpecialistName, string SpecialtyName, string StartUtc, string StartLocal, bool IsBooked);
public record SpecialtyDto(int Id, string Name);
public record DashboardResponse(List<AppointmentDto> Upcoming, List<AppointmentDto> Cancelled);

public class MedicalCenterFactory : WebApplicationFactory<Program>
{
    public readonly string DbPath;

    public MedicalCenterFactory()
    {
        DbPath = Path.GetFullPath($"test-medicalcenter-{Guid.NewGuid()}.db");
    }

protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            var dbContextDescriptor = services.SingleOrDefault(d => d.ServiceType == typeof(AppDbContext));
            if (dbContextDescriptor != null)
                services.Remove(dbContextDescriptor);

            services.AddDbContext<AppDbContext>(options =>
            {
                options.UseSqlite($"Data Source={DbPath}");
            });
        });

        builder.ConfigureAppConfiguration((context, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = $"Data Source={DbPath}"
            });
        });
    }
}
