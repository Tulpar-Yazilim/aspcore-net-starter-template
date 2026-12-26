using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataAccess.Migrations;

/// <inheritdoc />
public partial class _20261226232058_AccountRecovery : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "Email",
            table: "Accounts",
            type: "citext",
            maxLength: 250,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "text",
            oldNullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "PasswordResetSentAt",
            table: "Accounts",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<List<string>>(
            name: "RecoveryCodes",
            table: "Accounts",
            type: "text[]",
            nullable: false,
            defaultValueSql: "'{}'"); // for the accounts that exist already

        migrationBuilder.CreateIndex(
            name: "IX_Accounts_Email",
            table: "Accounts",
            column: "Email",
            unique: true,
            filter: "\"Status\" <> 'Deleted'");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Accounts_Email",
            table: "Accounts");

        migrationBuilder.DropColumn(
            name: "PasswordResetSentAt",
            table: "Accounts");

        migrationBuilder.DropColumn(
            name: "RecoveryCodes",
            table: "Accounts");

        migrationBuilder.AlterColumn<string>(
            name: "Email",
            table: "Accounts",
            type: "text",
            nullable: true,
            oldClrType: typeof(string),
            oldType: "citext",
            oldMaxLength: 250,
            oldNullable: true);
    }
}
