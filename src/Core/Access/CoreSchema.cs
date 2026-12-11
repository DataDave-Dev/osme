// SPDX-License-Identifier: LGPL-3.0-or-later
using Npgsql;

namespace Osme.Core.Access;

/// <summary>
/// The tables the core owns: company, accounts, roles, sessions, settings and the change log. Written by hand
/// following documents/arquitectura/base-de-datos.md, because the document engine does not
/// generate them (change 0-2-1, decision 1). Creates what is missing and never drops. The one
/// thing it alters is core.user_account, for the system account (change 0-2-2, decisions 11, 13 and 26).
/// </summary>
public static class CoreSchema
{
    /// <summary>Origin and internal name of the one system role. The interface translates it.</summary>
    public const string AdministratorRole = "core.administrator";

    // Arbitrary, fixed number: two servers starting at once on the same database take turns.
    private const long StartupLock = 0x4F534D45; // "OSME"

    private const string Structure = """
        CREATE SCHEMA IF NOT EXISTS core;

        CREATE TABLE IF NOT EXISTS core.user_account (
            id                   uuid        NOT NULL,
            username             text        NOT NULL,
            given_name           text,
            first_surname        text,
            second_surname       text,
            password_hash        text        NOT NULL,
            is_active            boolean     NOT NULL DEFAULT true,
            is_system            boolean     NOT NULL DEFAULT false,
            must_change_password boolean     NOT NULL DEFAULT false,
            failed_attempts      integer     NOT NULL DEFAULT 0,
            locked_until         timestamptz,
            created_at           timestamptz NOT NULL,
            created_by           uuid,
            updated_at           timestamptz NOT NULL,
            updated_by           uuid,
            version              integer     NOT NULL DEFAULT 1,
            custom               jsonb       NOT NULL DEFAULT '{}',
            CONSTRAINT pk_user_account PRIMARY KEY (id),
            CONSTRAINT uq_user_account__username UNIQUE (username),
            CONSTRAINT ck_user_account__username_lowercase CHECK (username = lower(username)),
            CONSTRAINT fk_user_account__created_by FOREIGN KEY (created_by) REFERENCES core.user_account (id),
            CONSTRAINT fk_user_account__updated_by FOREIGN KEY (updated_by) REFERENCES core.user_account (id)
        );
        CREATE INDEX IF NOT EXISTS ix_user_account__created_by ON core.user_account (created_by);
        CREATE INDEX IF NOT EXISTS ix_user_account__updated_by ON core.user_account (updated_by);

        -- An installation older than the system account: the mark is added, and the two names stop
        -- being mandatory for everyone to stay mandatory for people.
        ALTER TABLE core.user_account ADD COLUMN IF NOT EXISTS is_system boolean NOT NULL DEFAULT false;
        ALTER TABLE core.user_account ALTER COLUMN given_name DROP NOT NULL;
        ALTER TABLE core.user_account ALTER COLUMN first_surname DROP NOT NULL;
        DO $$
        BEGIN
            IF NOT EXISTS (
                SELECT 1 FROM pg_constraint
                WHERE conname = 'ck_user_account__person_name' AND conrelid = 'core.user_account'::regclass) THEN
                ALTER TABLE core.user_account ADD CONSTRAINT ck_user_account__person_name
                    CHECK (is_system OR (given_name IS NOT NULL AND first_surname IS NOT NULL));
            END IF;
        END $$;
        -- One system account, whoever writes to the table.
        CREATE UNIQUE INDEX IF NOT EXISTS uq_user_account__is_system ON core.user_account (is_system) WHERE is_system;

        CREATE TABLE IF NOT EXISTS core.company (
            id         uuid        NOT NULL,
            name       text        NOT NULL,
            is_active  boolean     NOT NULL DEFAULT true,
            created_at timestamptz NOT NULL,
            created_by uuid,
            updated_at timestamptz NOT NULL,
            updated_by uuid,
            version    integer     NOT NULL DEFAULT 1,
            custom     jsonb       NOT NULL DEFAULT '{}',
            CONSTRAINT pk_company PRIMARY KEY (id),
            CONSTRAINT fk_company__created_by FOREIGN KEY (created_by) REFERENCES core.user_account (id),
            CONSTRAINT fk_company__updated_by FOREIGN KEY (updated_by) REFERENCES core.user_account (id)
        );
        CREATE INDEX IF NOT EXISTS ix_company__created_by ON core.company (created_by);
        CREATE INDEX IF NOT EXISTS ix_company__updated_by ON core.company (updated_by);

        CREATE TABLE IF NOT EXISTS core.role (
            id         uuid        NOT NULL,
            name       text        NOT NULL,
            is_active  boolean     NOT NULL DEFAULT true,
            is_system  boolean     NOT NULL DEFAULT false,
            origin     text,
            is_renamed boolean     NOT NULL DEFAULT false,
            created_at timestamptz NOT NULL,
            created_by uuid,
            updated_at timestamptz NOT NULL,
            updated_by uuid,
            version    integer     NOT NULL DEFAULT 1,
            custom     jsonb       NOT NULL DEFAULT '{}',
            CONSTRAINT pk_role PRIMARY KEY (id),
            CONSTRAINT uq_role__origin UNIQUE (origin),
            CONSTRAINT fk_role__created_by FOREIGN KEY (created_by) REFERENCES core.user_account (id),
            CONSTRAINT fk_role__updated_by FOREIGN KEY (updated_by) REFERENCES core.user_account (id)
        );
        -- Unique whatever the case, active or not. An expression needs an index, not a constraint.
        CREATE UNIQUE INDEX IF NOT EXISTS uq_role__name ON core.role (lower(name));
        CREATE INDEX IF NOT EXISTS ix_role__created_by ON core.role (created_by);
        CREATE INDEX IF NOT EXISTS ix_role__updated_by ON core.role (updated_by);

        -- Existing installations gain is_renamed on core.role.
        ALTER TABLE core.role ADD COLUMN IF NOT EXISTS is_renamed boolean NOT NULL DEFAULT false;

        CREATE TABLE IF NOT EXISTS core.role_permission (
            id         uuid        NOT NULL,
            role_id    uuid        NOT NULL,
            -- A document of some package (itdesk.ticket.read): text, no foreign key across packages.
            permission text        NOT NULL,
            scope      text        NOT NULL DEFAULT 'all',
            created_at timestamptz NOT NULL,
            created_by uuid,
            CONSTRAINT pk_role_permission PRIMARY KEY (id),
            CONSTRAINT uq_role_permission__role_id_permission UNIQUE (role_id, permission),
            CONSTRAINT ck_role_permission__scope CHECK (scope IN ('all', 'own')),
            CONSTRAINT fk_role_permission__role_id FOREIGN KEY (role_id) REFERENCES core.role (id),
            CONSTRAINT fk_role_permission__created_by FOREIGN KEY (created_by) REFERENCES core.user_account (id)
        );
        CREATE INDEX IF NOT EXISTS ix_role_permission__created_by ON core.role_permission (created_by);

        CREATE TABLE IF NOT EXISTS core.role_user_account (
            id              uuid        NOT NULL,
            role_id         uuid        NOT NULL,
            user_account_id uuid        NOT NULL,
            created_at      timestamptz NOT NULL,
            created_by      uuid,
            CONSTRAINT pk_role_user_account PRIMARY KEY (id),
            CONSTRAINT uq_role_user_account__role_id_user_account_id UNIQUE (role_id, user_account_id),
            CONSTRAINT fk_role_user_account__role_id FOREIGN KEY (role_id) REFERENCES core.role (id),
            CONSTRAINT fk_role_user_account__user_account_id FOREIGN KEY (user_account_id) REFERENCES core.user_account (id),
            CONSTRAINT fk_role_user_account__created_by FOREIGN KEY (created_by) REFERENCES core.user_account (id)
        );
        CREATE INDEX IF NOT EXISTS ix_role_user_account__user_account_id ON core.role_user_account (user_account_id);
        CREATE INDEX IF NOT EXISTS ix_role_user_account__created_by ON core.role_user_account (created_by);

        CREATE TABLE IF NOT EXISTS core.session (
            id              uuid        NOT NULL,
            user_account_id uuid        NOT NULL,
            -- SHA-256 of the token; the token itself only lives in the cookie.
            token_hash      bytea       NOT NULL,
            created_at      timestamptz NOT NULL,
            last_seen_at    timestamptz NOT NULL,
            CONSTRAINT pk_session PRIMARY KEY (id),
            CONSTRAINT uq_session__token_hash UNIQUE (token_hash),
            CONSTRAINT fk_session__user_account_id FOREIGN KEY (user_account_id) REFERENCES core.user_account (id)
        );
        CREATE INDEX IF NOT EXISTS ix_session__user_account_id ON core.session (user_account_id);

        CREATE TABLE IF NOT EXISTS core.setting (
            id         uuid        NOT NULL,
            key        text        NOT NULL,
            value      jsonb       NOT NULL,
            updated_at timestamptz NOT NULL,
            updated_by uuid,
            CONSTRAINT pk_setting PRIMARY KEY (id),
            CONSTRAINT uq_setting__key UNIQUE (key),
            CONSTRAINT fk_setting__updated_by FOREIGN KEY (updated_by) REFERENCES core.user_account (id)
        );
        CREATE INDEX IF NOT EXISTS ix_setting__updated_by ON core.setting (updated_by);

        -- Who changed what and when: one row per creation or change of a record of any document.
        CREATE TABLE IF NOT EXISTS core.change_log (
            id              uuid        NOT NULL,
            occurred_at     timestamptz NOT NULL,
            user_account_id uuid,
            company_id      uuid,
            -- A document of some package (itdesk.ticket): text, no foreign key across packages.
            document_key    text        NOT NULL,
            record_id       uuid        NOT NULL,
            action          text        NOT NULL,
            -- [{"field", "old", "new"}], only the fields that changed.
            changes         jsonb       NOT NULL,
            CONSTRAINT pk_change_log PRIMARY KEY (id),
            CONSTRAINT ck_change_log__action CHECK (action IN ('create', 'update', 'comment', 'attach', 'detach')),
            CONSTRAINT fk_change_log__user_account_id FOREIGN KEY (user_account_id) REFERENCES core.user_account (id),
            CONSTRAINT fk_change_log__company_id FOREIGN KEY (company_id) REFERENCES core.company (id)
        );
        CREATE INDEX IF NOT EXISTS ix_change_log__document_key_record_id ON core.change_log (document_key, record_id);
        CREATE INDEX IF NOT EXISTS ix_change_log__occurred_at ON core.change_log (occurred_at);
        CREATE INDEX IF NOT EXISTS ix_change_log__user_account_id ON core.change_log (user_account_id);
        CREATE INDEX IF NOT EXISTS ix_change_log__company_id ON core.change_log (company_id);

        -- An installation made before comments and attachments takes their three actions from here on
        -- (change 0-3-3, decision 19). Replacing the constraint is not a change of any row.
        DO $$
        BEGIN
            IF NOT EXISTS (
                SELECT 1 FROM pg_constraint
                WHERE conrelid = 'core.change_log'::regclass AND conname = 'ck_change_log__action'
                  AND pg_get_constraintdef(oid) LIKE '%detach%') THEN
                ALTER TABLE core.change_log DROP CONSTRAINT IF EXISTS ck_change_log__action;
                ALTER TABLE core.change_log ADD CONSTRAINT ck_change_log__action
                    CHECK (action IN ('create', 'update', 'comment', 'attach', 'detach'));
            END IF;
        END
        $$;

        -- It only takes insertions, also from the server itself (decision 0034, point 19). Known
        -- limit: the owner of the table can still drop these triggers on purpose (change 0-3-1, decision 5).
        CREATE OR REPLACE FUNCTION core.change_log_refuse() RETURNS trigger LANGUAGE plpgsql AS $$
        BEGIN
            RAISE EXCEPTION 'core.change_log is append-only: % is refused', TG_OP USING ERRCODE = 'restrict_violation';
        END
        $$;
        CREATE OR REPLACE TRIGGER tg_change_log__no_update_delete BEFORE UPDATE OR DELETE ON core.change_log
            FOR EACH ROW EXECUTE FUNCTION core.change_log_refuse();
        CREATE OR REPLACE TRIGGER tg_change_log__no_truncate BEFORE TRUNCATE ON core.change_log
            FOR EACH STATEMENT EXECUTE FUNCTION core.change_log_refuse();

        -- What was said in a record of any document that takes comments (change 0-3-3, decision 5).
        CREATE TABLE IF NOT EXISTS core.comment (
            id           uuid        NOT NULL,
            -- A document of some package (itdesk.ticket): text, no foreign key across packages.
            document_key text        NOT NULL,
            record_id    uuid        NOT NULL,
            company_id   uuid,
            -- Empty when the comment only carries attachments.
            body         text,
            is_internal  boolean     NOT NULL DEFAULT false,
            created_at   timestamptz NOT NULL,
            created_by   uuid        NOT NULL,
            CONSTRAINT pk_comment PRIMARY KEY (id),
            CONSTRAINT fk_comment__company_id FOREIGN KEY (company_id) REFERENCES core.company (id),
            CONSTRAINT fk_comment__created_by FOREIGN KEY (created_by) REFERENCES core.user_account (id)
        );
        CREATE INDEX IF NOT EXISTS ix_comment__document_key_record_id ON core.comment (document_key, record_id);
        CREATE INDEX IF NOT EXISTS ix_comment__company_id ON core.comment (company_id);
        CREATE INDEX IF NOT EXISTS ix_comment__created_by ON core.comment (created_by);

        -- A published comment is neither changed nor deleted, also by the server itself
        -- (change 0-3-3, decision 1). Same known limit as the change log.
        CREATE OR REPLACE FUNCTION core.comment_refuse() RETURNS trigger LANGUAGE plpgsql AS $$
        BEGIN
            RAISE EXCEPTION 'core.comment is append-only: % is refused', TG_OP USING ERRCODE = 'restrict_violation';
        END
        $$;
        CREATE OR REPLACE TRIGGER tg_comment__no_update_delete BEFORE UPDATE OR DELETE ON core.comment
            FOR EACH ROW EXECUTE FUNCTION core.comment_refuse();
        CREATE OR REPLACE TRIGGER tg_comment__no_truncate BEFORE TRUNCATE ON core.comment
            FOR EACH STATEMENT EXECUTE FUNCTION core.comment_refuse();

        -- The files attached to a record or to one of its comments. The file itself is on disk,
        -- under the id of its row (change 0-3-3, decisions 3 and 21).
        CREATE TABLE IF NOT EXISTS core.attachment (
            id            uuid        NOT NULL,
            -- A document of some package (itdesk.ticket): text, no foreign key across packages.
            document_key  text        NOT NULL,
            record_id     uuid        NOT NULL,
            -- Empty for a file of the record itself, and while the file waits for its comment.
            comment_id    uuid,
            company_id    uuid,
            original_name text        NOT NULL,
            content_type  text        NOT NULL,
            size_bytes    bigint      NOT NULL,
            sha256        text        NOT NULL,
            is_pending    boolean     NOT NULL DEFAULT false,
            created_at    timestamptz NOT NULL,
            created_by    uuid        NOT NULL,
            -- A removed attachment keeps its row as the mark it leaves; its file is gone.
            removed_at    timestamptz,
            removed_by    uuid,
            CONSTRAINT pk_attachment PRIMARY KEY (id),
            CONSTRAINT fk_attachment__comment_id FOREIGN KEY (comment_id) REFERENCES core.comment (id),
            CONSTRAINT fk_attachment__company_id FOREIGN KEY (company_id) REFERENCES core.company (id),
            CONSTRAINT fk_attachment__created_by FOREIGN KEY (created_by) REFERENCES core.user_account (id),
            CONSTRAINT fk_attachment__removed_by FOREIGN KEY (removed_by) REFERENCES core.user_account (id)
        );
        CREATE INDEX IF NOT EXISTS ix_attachment__document_key_record_id ON core.attachment (document_key, record_id);
        CREATE INDEX IF NOT EXISTS ix_attachment__comment_id ON core.attachment (comment_id);
        CREATE INDEX IF NOT EXISTS ix_attachment__company_id ON core.attachment (company_id);
        CREATE INDEX IF NOT EXISTS ix_attachment__created_by ON core.attachment (created_by);
        CREATE INDEX IF NOT EXISTS ix_attachment__removed_by ON core.attachment (removed_by);
        """;

    /// <summary>Runs at every start, before any package is loaded.</summary>
    public static async Task EnsureAsync(NpgsqlDataSource dataSource, CancellationToken cancel = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginTransactionAsync(cancel);

        await using (var guard = new NpgsqlCommand("SELECT pg_advisory_xact_lock($1)", connection, transaction))
        {
            guard.Parameters.AddWithValue(StartupLock);
            await guard.ExecuteNonQueryAsync(cancel);
        }

        await using (var ddl = new NpgsqlCommand(Structure, connection, transaction))
            await ddl.ExecuteNonQueryAsync(cancel);

        await using (var administrator = new NpgsqlCommand("""
            INSERT INTO core.role (id, name, is_system, origin, created_at, updated_at)
            VALUES ($1, $2, true, $2, $3, $3)
            ON CONFLICT ON CONSTRAINT uq_role__origin DO NOTHING
            """, connection, transaction))
        {
            var now = DateTimeOffset.UtcNow;
            administrator.Parameters.AddWithValue(Guid.CreateVersion7(now));
            administrator.Parameters.AddWithValue(AdministratorRole);
            administrator.Parameters.AddWithValue(now);
            await administrator.ExecuteNonQueryAsync(cancel);
        }

        await transaction.CommitAsync(cancel);
    }
}
