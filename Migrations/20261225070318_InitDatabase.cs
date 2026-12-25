using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace _2321050056_NgoGiaLoc_baithiPTPMQL.Migrations
{
    /// <inheritdoc />
    public partial class InitDatabase : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ExamSessions",
                columns: table => new
                {
                    SessionId = table.Column<string>(type: "TEXT", nullable: false),
                    SessionName = table.Column<string>(type: "TEXT", nullable: false),
                    ExamDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    PassScore = table.Column<double>(type: "REAL", nullable: false, defaultValue: 5.0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExamSessions", x => x.SessionId);
                    table.CheckConstraint("CK_ExamSessions_PassScore", "PassScore BETWEEN 0 AND 10");
                });

            migrationBuilder.CreateTable(
                name: "Faculties",
                columns: table => new
                {
                    FacultyId = table.Column<string>(type: "TEXT", nullable: false),
                    FacultyName = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Faculties", x => x.FacultyId);
                });

            migrationBuilder.CreateTable(
                name: "NumberSequences",
                columns: table => new
                {
                    Prefix = table.Column<string>(type: "TEXT", maxLength: 6, nullable: false),
                    LastNumber = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NumberSequences", x => x.Prefix);
                    table.CheckConstraint("CK_NumberSequences_LastNumber", "LastNumber BETWEEN 1 AND 9999");
                    table.CheckConstraint("CK_NumberSequences_Prefix", "length(Prefix) = 6 AND Prefix NOT GLOB '*[^0-9]*'");
                });

            migrationBuilder.CreateTable(
                name: "ExamResults",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    StudentCode = table.Column<string>(type: "TEXT", nullable: false),
                    FullName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    EnrollmentYear = table.Column<int>(type: "INTEGER", nullable: false),
                    TrainingSystem = table.Column<string>(type: "TEXT", maxLength: 2, nullable: false),
                    MajorCode = table.Column<string>(type: "TEXT", maxLength: 2, nullable: false),
                    FacultyId = table.Column<string>(type: "TEXT", nullable: true),
                    SessionId = table.Column<string>(type: "TEXT", nullable: false),
                    TheoryScore = table.Column<double>(type: "REAL", nullable: false),
                    PracticeScore = table.Column<double>(type: "REAL", nullable: false),
                    TotalScore = table.Column<double>(type: "REAL", nullable: false, computedColumnSql: "round((TheoryScore + PracticeScore) / 2.0, 2)", stored: true),
                    IsPassed = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExamResults", x => x.Id);
                    table.CheckConstraint("CK_ExamResults_EnrollmentYear", "EnrollmentYear BETWEEN 2000 AND 2099");
                    table.CheckConstraint("CK_ExamResults_FullName", "FullName = trim(FullName) AND length(FullName) BETWEEN 1 AND 120");
                    table.CheckConstraint("CK_ExamResults_Id", "length(Id) = 10 AND Id NOT GLOB '*[^0-9]*'");
                    table.CheckConstraint("CK_ExamResults_MajorCode", "MajorCode IN ('01', '02', '03', '04', '05')");
                    table.CheckConstraint("CK_ExamResults_PracticeScore", "PracticeScore BETWEEN 0 AND 10");
                    table.CheckConstraint("CK_ExamResults_StudentCode", "length(trim(StudentCode)) > 0");
                    table.CheckConstraint("CK_ExamResults_TheoryScore", "TheoryScore BETWEEN 0 AND 10");
                    table.CheckConstraint("CK_ExamResults_TrainingSystem", "TrainingSystem IN ('21', '22', '23')");
                    table.ForeignKey(
                        name: "FK_ExamResults_ExamSessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "ExamSessions",
                        principalColumn: "SessionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExamResults_Faculties_FacultyId",
                        column: x => x.FacultyId,
                        principalTable: "Faculties",
                        principalColumn: "FacultyId",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.InsertData(
                table: "ExamSessions",
                columns: new[] { "SessionId", "ExamDate", "PassScore", "SessionName" },
                values: new object[,]
                {
                    { "2026-01", new DateTime(2026, 11, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), 5.0, "Đợt 1 năm 2026" },
                    { "2026-02", new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Unspecified), 5.0, "Đợt 2 năm 2026" }
                });

            migrationBuilder.InsertData(
                table: "Faculties",
                columns: new[] { "FacultyId", "FacultyName" },
                values: new object[,]
                {
                    { "CNTT", "Công nghệ thông tin" },
                    { "CODIEN", "Cơ - Điện" },
                    { "DAUKHI", "Dầu khí và Năng lượng" },
                    { "DIACHAT", "Khoa học và Kỹ thuật Địa chất" },
                    { "KTQTKD", "Kinh tế và Quản trị kinh doanh" },
                    { "MO", "Mỏ" },
                    { "XAYDUNG", "Xây dựng" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_ExamResults_FacultyId",
                table: "ExamResults",
                column: "FacultyId");

            migrationBuilder.CreateIndex(
                name: "IX_ExamResults_SessionId",
                table: "ExamResults",
                column: "SessionId");

            migrationBuilder.Sql("""
                CREATE TRIGGER TR_ExamResults_SetPassedOnInsert
                AFTER INSERT ON ExamResults
                BEGIN
                    UPDATE ExamResults
                    SET IsPassed = NEW.TotalScore >= (
                        SELECT PassScore FROM ExamSessions WHERE SessionId = NEW.SessionId
                    )
                    WHERE Id = NEW.Id;
                END;
                """);

            migrationBuilder.Sql("""
                CREATE TRIGGER TR_ExamResults_SetPassedOnUpdate
                AFTER UPDATE OF TheoryScore, PracticeScore, SessionId ON ExamResults
                BEGIN
                    UPDATE ExamResults
                    SET IsPassed = NEW.TotalScore >= (
                        SELECT PassScore FROM ExamSessions WHERE SessionId = NEW.SessionId
                    )
                    WHERE Id = NEW.Id;
                END;
                """);

            migrationBuilder.Sql("""
                CREATE TRIGGER TR_ExamSessions_RefreshPassedOnUpdate
                AFTER UPDATE OF PassScore ON ExamSessions
                WHEN NEW.PassScore <> OLD.PassScore
                BEGIN
                    UPDATE ExamResults
                    SET IsPassed = TotalScore >= NEW.PassScore
                    WHERE SessionId = NEW.SessionId;
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER TR_ExamSessions_RefreshPassedOnUpdate;");

            migrationBuilder.DropTable(
                name: "ExamResults");

            migrationBuilder.DropTable(
                name: "NumberSequences");

            migrationBuilder.DropTable(
                name: "ExamSessions");

            migrationBuilder.DropTable(
                name: "Faculties");
        }
    }
}
