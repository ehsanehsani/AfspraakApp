namespace AfspraakApp.Models;

public record RegisterApiRequest(string? Email, string? Password, string? Role, string? Specialty);

public record LoginApiRequest(string? Email, string? Password);

public record AppointmentCreateApiRequest(int PatientId, int DoctorId, string? Date, string? TimeSlot);
