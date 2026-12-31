using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261231011421_AddPhoneSignIns : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "LastRefreshTokenId",
            table: "OAuthGrants",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "LastUsedAt",
            table: "OAuthGrants",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PhoneName",
            table: "OAuthGrants",
            type: "character varying(60)",
            maxLength: 60,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "LastRefreshTokenId",
            table: "OAuthGrants");

        migrationBuilder.DropColumn(
            name: "LastUsedAt",
            table: "OAuthGrants");

        migrationBuilder.DropColumn(
            name: "PhoneName",
            table: "OAuthGrants");
    }
}
