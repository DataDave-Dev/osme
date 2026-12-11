// SPDX-License-Identifier: LGPL-3.0-or-later
using Osme.Core.Access;

namespace Osme.Tests;

public class CoreSchemaTests
{
    private const string CatalogColumns = "created_at,created_by,custom,id,updated_at,updated_by,version";

    [Fact]
    public async Task Two_starts_on_an_empty_database_leave_the_eight_tables_and_one_system_role()
    {
        await using var database = await TestDatabase.CreateAsync();

        await CoreSchema.EnsureAsync(database.DataSource);
        await CoreSchema.EnsureAsync(database.DataSource);

        var tables = await database.ScalarAsync<string>("""
            SELECT string_agg(table_name, ',' ORDER BY table_name)
            FROM information_schema.tables WHERE table_schema = 'core'
            """);
        Assert.Equal("attachment,change_log,comment,company,role,role_permission,role_user_account,session,setting,user_account", tables);

        Assert.Equal(1L, await database.ScalarAsync<long>("SELECT count(*) FROM core.role WHERE is_system"));
        Assert.Equal(
            "core.administrator|core.administrator|true",
            await database.ScalarAsync<string>("SELECT name || '|' || origin || '|' || is_active FROM core.role"));
    }

    [Theory]
    [InlineData("company", CatalogColumns + ",is_active,name")]
    [InlineData("user_account", CatalogColumns
        + ",failed_attempts,first_surname,given_name,is_active,is_system,locked_until,must_change_password,password_hash,second_surname,username")]
    [InlineData("role", CatalogColumns + ",is_active,is_renamed,is_system,name,origin")]
    [InlineData("role_permission", "created_at,created_by,id,permission,role_id,scope")]
    [InlineData("role_user_account", "created_at,created_by,id,role_id,user_account_id")]
    [InlineData("session", "created_at,id,last_seen_at,token_hash,user_account_id")]
    [InlineData("setting", "id,key,updated_at,updated_by,value")]
    [InlineData("change_log", "action,changes,company_id,document_key,id,occurred_at,record_id,user_account_id")]
    [InlineData("comment", "body,company_id,created_at,created_by,document_key,id,is_internal,record_id")]
    [InlineData("attachment", "comment_id,company_id,content_type,created_at,created_by,document_key,id,is_pending,original_name,record_id,removed_at,removed_by,sha256,size_bytes")]
    public async Task Each_table_has_the_agreed_columns(string table, string expected)
    {
        await using var database = await TestDatabase.CreateAsync();
        await CoreSchema.EnsureAsync(database.DataSource);

        var columns = await database.ScalarAsync<string>($"""
            SELECT string_agg(column_name, ',' ORDER BY column_name)
            FROM information_schema.columns WHERE table_schema = 'core' AND table_name = '{table}'
            """);

        Assert.Equal(string.Join(',', expected.Split(',').Order(StringComparer.Ordinal)), columns);
    }

    [Fact]
    public async Task Usernames_and_role_names_cannot_repeat_whatever_the_case()
    {
        await using var database = await TestDatabase.CreateAsync();
        await CoreSchema.EnsureAsync(database.DataSource);
        const string role = "INSERT INTO core.role (id, name, created_at, updated_at) VALUES (gen_random_uuid(), '{0}', now(), now())";
        const string account = "INSERT INTO core.user_account (id, username, given_name, first_surname, password_hash, created_at, updated_at) "
            + "VALUES (gen_random_uuid(), '{0}', 'Someone', 'Else', 'x', now(), now())";
        await database.ScalarAsync<object>(string.Format(role, "Auditor"));
        await database.ScalarAsync<object>(string.Format(account, "mlopez"));

        var repeatedRole = await Assert.ThrowsAsync<Npgsql.PostgresException>(
            () => database.ScalarAsync<object>(string.Format(role, "AUDITOR")));
        var repeatedAccount = await Assert.ThrowsAsync<Npgsql.PostgresException>(
            () => database.ScalarAsync<object>(string.Format(account, "mlopez")));

        Assert.Equal("uq_role__name", repeatedRole.ConstraintName);
        Assert.Equal("uq_user_account__username", repeatedAccount.ConstraintName);
    }

    private const string LogRow = """
        INSERT INTO core.change_log (id, occurred_at, document_key, record_id, action, changes)
        VALUES (gen_random_uuid(), now(), 'sample.request', gen_random_uuid(), 'create', '[]')
        """;

    /// <summary>
    /// The change log only takes insertions, also from the user the server connects with
    /// (decision 0034, point 19; change 0-3-1, decision 5).
    /// </summary>
    [Theory]
    [InlineData("UPDATE core.change_log SET document_key = 'tampered'")]
    [InlineData("UPDATE core.change_log SET changes = '[]' WHERE false OR true")]
    [InlineData("DELETE FROM core.change_log")]
    [InlineData("TRUNCATE core.change_log")]
    [InlineData("TRUNCATE core.change_log, core.setting CASCADE")]
    public async Task The_database_refuses_to_change_delete_or_empty_the_change_log(string tampering)
    {
        await using var database = await TestDatabase.CreateAsync();
        await CoreSchema.EnsureAsync(database.DataSource);
        await CoreSchema.EnsureAsync(database.DataSource);
        await database.ScalarAsync<object>(LogRow);
        await database.ScalarAsync<object>(LogRow);

        var refused = await Assert.ThrowsAsync<Npgsql.PostgresException>(() => database.ScalarAsync<object>(tampering));

        Assert.Contains("append-only", refused.MessageText);
        Assert.Equal(2L, await database.ScalarAsync<long>("SELECT count(*) FROM core.change_log WHERE document_key = 'sample.request'"));
    }

    [Fact]
    public async Task The_change_log_takes_only_the_two_actions_it_knows()
    {
        await using var database = await TestDatabase.CreateAsync();
        await CoreSchema.EnsureAsync(database.DataSource);

        var refused = await Assert.ThrowsAsync<Npgsql.PostgresException>(
            () => database.ScalarAsync<object>(LogRow.Replace("'create'", "'delete'")));

        Assert.Equal("ck_change_log__action", refused.ConstraintName);
    }
}
