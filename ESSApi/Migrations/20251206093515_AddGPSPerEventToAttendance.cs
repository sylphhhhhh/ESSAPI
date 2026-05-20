using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ESSApi.Migrations
{
    /// <inheritdoc />
    public partial class AddGPSPerEventToAttendance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "Longitude",
                table: "Attendances",
                newName: "CheckOutLongitude");

            migrationBuilder.RenameColumn(
                name: "Latitude",
                table: "Attendances",
                newName: "CheckOutLatitude");

            migrationBuilder.AddColumn<double>(
                name: "BreakInLatitude",
                table: "Attendances",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "BreakInLongitude",
                table: "Attendances",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "BreakInTime",
                table: "Attendances",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "BreakOutLatitude",
                table: "Attendances",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "BreakOutLongitude",
                table: "Attendances",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "BreakOutTime",
                table: "Attendances",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CheckInLatitude",
                table: "Attendances",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CheckInLongitude",
                table: "Attendances",
                type: "float",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BreakInLatitude",
                table: "Attendances");

            migrationBuilder.DropColumn(
                name: "BreakInLongitude",
                table: "Attendances");

            migrationBuilder.DropColumn(
                name: "BreakInTime",
                table: "Attendances");

            migrationBuilder.DropColumn(
                name: "BreakOutLatitude",
                table: "Attendances");

            migrationBuilder.DropColumn(
                name: "BreakOutLongitude",
                table: "Attendances");

            migrationBuilder.DropColumn(
                name: "BreakOutTime",
                table: "Attendances");

            migrationBuilder.DropColumn(
                name: "CheckInLatitude",
                table: "Attendances");

            migrationBuilder.DropColumn(
                name: "CheckInLongitude",
                table: "Attendances");

            migrationBuilder.RenameColumn(
                name: "CheckOutLongitude",
                table: "Attendances",
                newName: "Longitude");

            migrationBuilder.RenameColumn(
                name: "CheckOutLatitude",
                table: "Attendances",
                newName: "Latitude");
        }
    }
}
