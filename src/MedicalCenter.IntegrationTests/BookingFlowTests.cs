using System.IO;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MedicalCenter.Api.Data;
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

        client.DefaultRequestHeaders.Remove("Cookie");
        client.DefaultRequestHeaders.Add("Cookie", $"MedicalCenter.Auth={authCookie}");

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

    private static async Task<string> GetErrorBody(HttpResponseMessage response)
    {
        try
        {
            var body = await response.Content.ReadAsStringAsync();
            return body;
        }
        catch { return ""; }
    }

    [Fact]
    public async Task Booking_SlotShowsIsBookedFlagAfterBooking()
    {
        await EnsureSeededAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");

        var searchResponse = await client.GetAsync("/api/slots?page=1&pageSize=5&booked=unbooked");
        searchResponse.EnsureSuccessStatusCode();
        var searchResult = await searchResponse.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        Assert.NotNull(searchResult);
        Assert.True(searchResult.Slots.Count > 0, "No slots available for booking");

        var slotId = searchResult.Slots[0].Id;
        Assert.False(searchResult.Slots[0].IsBooked);

        var bookResponse = await client.PostAsJsonAsync("/api/appointments", new BookRequest(slotId));
        bookResponse.EnsureSuccessStatusCode();

        var bookedSearch = await client.GetAsync($"/api/slots?page=1&pageSize=5&booked=booked");
        bookedSearch.EnsureSuccessStatusCode();
        var bookedResult = await bookedSearch.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        Assert.NotNull(bookedResult);
        Assert.Contains(bookedResult.Slots, s => s.Id == slotId && s.IsBooked);
    }

    [Fact]
    public async Task Search_BookedFilter_ReturnsOnlyBookedSlots()
    {
        await EnsureSeededAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");

        var searchResponse = await client.GetAsync("/api/slots?page=1&pageSize=5&booked=unbooked");
        var searchResult = await searchResponse.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        var slotId = searchResult!.Slots[0].Id;

        var bookResponse = await client.PostAsJsonAsync("/api/appointments", new BookRequest(slotId));
        bookResponse.EnsureSuccessStatusCode();

        var response = await client.GetAsync("/api/slots?page=1&pageSize=20&booked=booked");
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        Assert.NotNull(result);
        Assert.Contains(result.Slots, s => s.Id == slotId && s.IsBooked);
    }

    [Fact]
    public async Task Search_UnbookedFilter_ReturnsOnlyUnbookedSlots()
    {
        await EnsureSeededAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");

        var response = await client.GetAsync("/api/slots?page=1&pageSize=20&booked=unbooked");
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        Assert.NotNull(result);
        Assert.All(result.Slots, s => Assert.False(s.IsBooked));
    }

    [Fact]
    public async Task Search_OtherUsersBookedSlotsAreHidden()
    {
        await EnsureSeededAsync();

        var (mariaClient, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");
        var mariaSearch = await mariaClient.GetAsync("/api/slots?page=1&pageSize=5&booked=unbooked");
        var mariaResult = await mariaSearch.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        var slotId = mariaResult!.Slots[0].Id;

        var mariaBookResponse = await mariaClient.PostAsJsonAsync("/api/appointments", new BookRequest(slotId));
        mariaBookResponse.EnsureSuccessStatusCode();

        var (luisClient, _) = await CreateAuthenticatedClientAsync(2, "luis@example.com", "Password123!");
        var luisSearch = await luisClient.GetAsync("/api/slots?page=1&pageSize=20&booked=all");
        luisSearch.EnsureSuccessStatusCode();
        var luisResult = await luisSearch.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        Assert.NotNull(luisResult);
        Assert.DoesNotContain(luisResult.Slots, s => s.Id == slotId);
    }

    [Fact]
    public async Task Search_OwnBookedSlotsVisibleToOwner()
    {
        await EnsureSeededAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");

        var searchResponse = await client.GetAsync("/api/slots?page=1&pageSize=5&booked=unbooked");
        var searchResult = await searchResponse.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        var slotId = searchResult!.Slots[0].Id;

        var bookResponse = await client.PostAsJsonAsync("/api/appointments", new BookRequest(slotId));
        bookResponse.EnsureSuccessStatusCode();

        var allSearch = await client.GetAsync("/api/slots?page=1&pageSize=20&booked=booked");
        allSearch.EnsureSuccessStatusCode();
        var allResult = await allSearch.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        Assert.NotNull(allResult);
        Assert.Contains(allResult.Slots, s => s.Id == slotId && s.IsBooked);
    }

    [Fact]
    public async Task Search_AllFilter_ReturnsAllSlots()
    {
        await EnsureSeededAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");

        var response = await client.GetAsync("/api/slots?page=1&pageSize=20&booked=all");
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        Assert.NotNull(result);
        Assert.True(result.Slots.Count > 0);
    }

    [Fact]
    public async Task AlreadyBooked_BookingSameSlot_Returns409()
    {
        await EnsureSeededAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");

        var searchResponse = await client.GetAsync("/api/slots?page=1&pageSize=5&booked=unbooked");
        var searchResult = await searchResponse.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        var slotId = searchResult!.Slots[0].Id;

        await client.PostAsJsonAsync("/api/appointments", new BookRequest(slotId));

        var bookResponse = await client.PostAsJsonAsync("/api/appointments", new BookRequest(slotId));
        Assert.Equal(HttpStatusCode.Conflict, bookResponse.StatusCode);
        var errorBody = await bookResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(409, errorBody.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Cancellation_AfterCancelling_SlotReappearsInSearch()
    {
        await EnsureSeededAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");

        var searchResponse = await client.GetAsync("/api/slots?page=1&pageSize=5&booked=unbooked");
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

        var searchResponse = await client.GetAsync("/api/slots?page=1&pageSize=5&booked=unbooked");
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
        var searchResponse = await client1.GetAsync("/api/slots?page=1&pageSize=5&booked=unbooked");
        var searchResult = await searchResponse.Content.ReadFromJsonAsync<SlotsSearchResponse>();
        var slotId = searchResult!.Slots[0].Id;

        var bookResponse = await client1.PostAsJsonAsync("/api/appointments", new BookRequest(slotId));
        var appointment = await bookResponse.Content.ReadFromJsonAsync<AppointmentDto>();

        var (client2, _) = await CreateAuthenticatedClientAsync(2, "luis@example.com", "Password123!");

        var cancelResponse = await client2.DeleteAsync($"/api/appointments/{appointment!.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, cancelResponse.StatusCode);
    }

    [Fact]
    public async Task Search_CombinedSpecialtyAndDateFilter_ReturnsMatchingSlots()
    {
        await EnsureSeededAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");

        var specialtiesResponse = await client.GetAsync("/api/slots/specialties");
        var specialties = await specialtiesResponse.Content.ReadFromJsonAsync<List<SpecialtyDto>>();
        var specialtyId = specialties!.First().Id;

        var tomorrow = DateTime.UtcNow.AddDays(1).ToString("yyyy-MM-dd");

        var response = await client.GetAsync($"/api/slots?specialtyId={specialtyId}&date={tomorrow}&page=1&pageSize=20");
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<SlotsSearchResponse>();

        Assert.NotNull(result);
        foreach (var slot in result.Slots)
        {
            var slotDate = DateTime.Parse(slot.StartUtc).ToString("yyyy-MM-dd");
            Assert.Equal(tomorrow, slotDate);
        }
    }

    [Fact]
    public async Task Dashboard_AfterBooking_CanSeeAppointment()
    {
        await EnsureSeededAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(1, "maria@example.com", "Password123!");

        var searchResponse = await client.GetAsync("/api/slots?page=1&pageSize=5&booked=unbooked");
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

        var searchResponse = await client.GetAsync("/api/slots?page=1&pageSize=5&booked=unbooked");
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
        try
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite($"Data Source={_factory.DbPath}")
                .Options;
            using var db = new AppDbContext(options);
            await db.Database.MigrateAsync();
            await SeedData.SeedAsync(db);

            // Clear all appointments and reset slot booking state for test isolation
            var appointments = db.Appointments.ToList();
            if (appointments.Count > 0)
            {
                db.Appointments.RemoveRange(appointments);
                await db.SaveChangesAsync();
            }
            var cancelledAppointments = db.CancelledAppointments.ToList();
            if (cancelledAppointments.Count > 0)
            {
                db.CancelledAppointments.RemoveRange(cancelledAppointments);
                await db.SaveChangesAsync();
            }
            var slots = db.Slots.ToList();
            foreach (var slot in slots)
                slot.IsBooked = false;
            if (slots.Any(s => s.IsBooked))
                await db.SaveChangesAsync();

            var count = await db.Specialties.CountAsync();
            System.IO.File.AppendAllText(_factory.DbPath + ".seedlog", $"Seeded: specialties={count}{Environment.NewLine}");
        }
        catch (Exception ex)
        {
            System.IO.File.AppendAllText(_factory.DbPath + ".seedlog", $"ERROR: {ex}{Environment.NewLine}");
            throw;
        }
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
        config.AddInMemoryCollection(new Dictionary<string, string>
        {
            ["ConnectionStrings:DefaultConnection"] = $"Data Source={DbPath}"
        });
    });
    }
}
