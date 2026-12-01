using SaludConecta.Consent.Application.Audit;
using SaludConecta.Consent.Application.Integrity;
using SaludConecta.Consent.Interfaces.Resources;

namespace SaludConecta.Consent.Interfaces.Assemblers;

public static class AuditResourceAssembler
{
    public static AccessRecordResource ToResource(AccessRecordView view) => new(
        view.RecordId,
        view.AccessedAt,
        ConsentResourceAssembler.ToResource(view.Actor),
        view.Establishment is { } establishment ? new EstablishmentSummaryResource(establishment.EstablishmentId, establishment.Name) : null,
        view.Category,
        view.ResourceDescription,
        view.LegalBasis,
        view.ConsentId,
        view.EmergencyAccessId);

    public static AccessRecordDetailResource ToResource(AccessRecordDetailView view)
    {
        var record = ToResource(view.Record);
        return new AccessRecordDetailResource(
            record.RecordId,
            record.AccessedAt,
            record.Actor,
            record.Establishment,
            record.Category,
            record.ResourceDescription,
            record.LegalBasis,
            record.ConsentId,
            record.EmergencyAccessId,
            view.ConsentAtAccessTime is { } consent ? ConsentResourceAssembler.ToResource(consent) : null,
            view.EmergencyAccess is { } emergency ? EmergencyAccessResourceAssembler.ToResource(emergency) : null);
    }

    public static VerificationResultResource ToResource(VerificationView view) =>
        new(view.Result, view.CheckedAt, view.AnchoredAt, view.TransactionHash, view.ContentHash);

    public static DevAnchorResource ToResource(AnchorView view) =>
        new(view.AnchorId, view.PeriodId, view.Period, view.LeafCount, view.Status, view.TransactionHash, view.AnchoredAt);
}
