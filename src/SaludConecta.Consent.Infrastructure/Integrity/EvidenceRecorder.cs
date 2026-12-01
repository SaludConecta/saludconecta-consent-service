using SaludConecta.Consent.Application.Integrity;

namespace SaludConecta.Consent.Infrastructure.Integrity;

/// <summary>Scoped queue of evidence subjects; the unit of work drains it inside its transaction.</summary>
internal sealed class EvidenceRecorder : IEvidenceRecorder
{
    private readonly List<EvidenceSubject> _pending = [];

    public bool HasPending => _pending.Count > 0;

    public void Record(EvidenceSubject subject)
    {
        ArgumentNullException.ThrowIfNull(subject);
        _pending.Add(subject);
    }

    public IReadOnlyList<EvidenceSubject> TakePending()
    {
        var pending = _pending.ToList();
        _pending.Clear();
        return pending;
    }
}
