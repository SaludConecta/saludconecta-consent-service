using SaludConecta.Consent.Application.Abstractions;

namespace SaludConecta.Consent.IntegrationTests.Infrastructure;

/// <summary>Fresh users per test (registered in the fake IAM), so tests never share state.</summary>
public sealed record TestPatient(Guid AccountId, Guid PatientId, string FullName);

public sealed record TestStaff(Guid AccountId, Guid EstablishmentId, string FullName);

public static class TestPeople
{
    public static readonly EstablishmentReference SantaRosa = new(Guid.Parse("11111111-0000-0000-0000-000000000001"), "C.S. Santa Rosa");
    public static readonly EstablishmentReference HospitalRegional = new(Guid.Parse("11111111-0000-0000-0000-000000000002"), "Hospital Regional");

    public static TestPatient NewPatient(this ConsentApiFactory factory, string fullName = "Rosa Huamán")
    {
        var patient = new TestPatient(Guid.NewGuid(), Guid.NewGuid(), fullName);
        factory.Identity.Add(new DirectoryUser(patient.AccountId, "PATIENT", fullName, null, patient.PatientId, "ACTIVE", true));
        return patient;
    }

    /// <summary>A known patient without account (like Jorge Quispe): IAM answers by patientId only.</summary>
    public static TestPatient NewPatientWithoutAccount(this ConsentApiFactory factory, string fullName = "Jorge Quispe")
    {
        var patientId = Guid.NewGuid();
        factory.Identity.Add(new DirectoryUser(patientId, "PATIENT", fullName, null, patientId, "ACTIVE", false));
        return new TestPatient(Guid.Empty, patientId, fullName);
    }

    public static TestStaff NewProfessional(this ConsentApiFactory factory, string fullName = "Luis Mendoza", EstablishmentReference? establishment = null)
    {
        establishment ??= SantaRosa;
        var professional = new TestStaff(Guid.NewGuid(), establishment.EstablishmentId, fullName);
        factory.Identity.Add(new DirectoryUser(professional.AccountId, "PROFESSIONAL", fullName, establishment, null, "ACTIVE", true));
        return professional;
    }

    public static TestStaff NewAdmin(this ConsentApiFactory factory, EstablishmentReference? establishment = null)
    {
        establishment ??= SantaRosa;
        var admin = new TestStaff(Guid.NewGuid(), establishment.EstablishmentId, "Ana Admin");
        factory.Identity.Add(new DirectoryUser(admin.AccountId, "ADMIN", admin.FullName, establishment, null, "ACTIVE", true));
        return admin;
    }

    public static HttpClient ClientFor(this ConsentApiFactory factory, TestPatient patient) =>
        factory.CreateClientWithToken(TestJwt.Patient(patient.AccountId, patient.PatientId));

    public static HttpClient ClientFor(this ConsentApiFactory factory, TestStaff staff, string role = "PROFESSIONAL") =>
        factory.CreateClientWithToken(role == "ADMIN"
            ? TestJwt.Admin(staff.AccountId, staff.EstablishmentId)
            : TestJwt.Professional(staff.AccountId, staff.EstablishmentId));

    public static HttpClient ServiceClient(this ConsentApiFactory factory) => factory.CreateClientWithToken(TestJwt.Service());
}
