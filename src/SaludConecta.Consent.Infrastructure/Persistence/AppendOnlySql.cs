namespace SaludConecta.Consent.Infrastructure.Persistence;

/// <summary>
/// SQL used by migrations to make tables insert-only for the application user: UPDATE, DELETE and TRUNCATE are
/// revoked and, as a second barrier that also stops the table owner, rejected by triggers.
/// </summary>
internal static class AppendOnlySql
{
    public const string CreateRejectFunction = """
        CREATE OR REPLACE FUNCTION reject_append_only_mutation() RETURNS trigger LANGUAGE plpgsql AS $$
        BEGIN
            RAISE EXCEPTION 'Table % is insert-only', TG_TABLE_NAME USING ERRCODE = 'insufficient_privilege';
        END
        $$;
        """;

    public const string DropRejectFunction = "DROP FUNCTION IF EXISTS reject_append_only_mutation();";

    /// <summary>Full protection: no UPDATE, DELETE or TRUNCATE at all.</summary>
    public static string Protect(string table) => $"""
        CREATE TRIGGER {table}_reject_update BEFORE UPDATE ON {table} FOR EACH ROW EXECUTE FUNCTION reject_append_only_mutation();
        CREATE TRIGGER {table}_reject_delete BEFORE DELETE ON {table} FOR EACH ROW EXECUTE FUNCTION reject_append_only_mutation();
        CREATE TRIGGER {table}_reject_truncate BEFORE TRUNCATE ON {table} FOR EACH STATEMENT EXECUTE FUNCTION reject_append_only_mutation();
        REVOKE UPDATE, DELETE, TRUNCATE ON {table} FROM CURRENT_USER;
        """;

    public static string Unprotect(string table) => $"""
        DROP TRIGGER IF EXISTS {table}_reject_update ON {table};
        DROP TRIGGER IF EXISTS {table}_reject_delete ON {table};
        DROP TRIGGER IF EXISTS {table}_reject_truncate ON {table};
        GRANT UPDATE, DELETE, TRUNCATE ON {table} TO CURRENT_USER;
        """;

    /// <summary>evidence_entries: insert-only, except that anchor_id can be set once (NULL → anchor).</summary>
    public const string ProtectEvidenceEntries = """
        CREATE OR REPLACE FUNCTION guard_evidence_entry_update() RETURNS trigger LANGUAGE plpgsql AS $$
        BEGIN
            IF OLD.anchor_id IS NULL AND NEW.anchor_id IS NOT NULL
               AND (NEW.id, NEW.subject_type, NEW.subject_id, NEW.chain_key, NEW.sequence, NEW.content_hash,
                    NEW.previous_hash, NEW.signature, NEW.signing_key_id, NEW.created_at)
                   IS NOT DISTINCT FROM
                   (OLD.id, OLD.subject_type, OLD.subject_id, OLD.chain_key, OLD.sequence, OLD.content_hash,
                    OLD.previous_hash, OLD.signature, OLD.signing_key_id, OLD.created_at) THEN
                RETURN NEW;
            END IF;
            RAISE EXCEPTION 'evidence_entries is insert-only (only anchor_id can be set, once)'
                USING ERRCODE = 'insufficient_privilege';
        END
        $$;
        CREATE TRIGGER evidence_entries_guard_update BEFORE UPDATE ON evidence_entries FOR EACH ROW EXECUTE FUNCTION guard_evidence_entry_update();
        CREATE TRIGGER evidence_entries_reject_delete BEFORE DELETE ON evidence_entries FOR EACH ROW EXECUTE FUNCTION reject_append_only_mutation();
        CREATE TRIGGER evidence_entries_reject_truncate BEFORE TRUNCATE ON evidence_entries FOR EACH STATEMENT EXECUTE FUNCTION reject_append_only_mutation();
        REVOKE UPDATE, DELETE, TRUNCATE ON evidence_entries FROM CURRENT_USER;
        GRANT UPDATE (anchor_id) ON evidence_entries TO CURRENT_USER;
        """;

    public const string UnprotectEvidenceEntries = """
        DROP TRIGGER IF EXISTS evidence_entries_guard_update ON evidence_entries;
        DROP TRIGGER IF EXISTS evidence_entries_reject_delete ON evidence_entries;
        DROP TRIGGER IF EXISTS evidence_entries_reject_truncate ON evidence_entries;
        DROP FUNCTION IF EXISTS guard_evidence_entry_update();
        """;
}
