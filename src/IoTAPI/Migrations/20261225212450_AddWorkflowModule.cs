using System;
using Microsoft.EntityFrameworkCore.Migrations;

namespace IoTAPI.Migrations
{
    public partial class AddWorkflowModule : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "workflowid",
                table: "iot_task",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "workflowrunid",
                table: "iot_task",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "iot_workflow",
                columns: table => new
                {
                    id = table.Column<long>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    name = table.Column<string>(maxLength: 200, nullable: false),
                    description = table.Column<string>(nullable: true),
                    enabled = table.Column<bool>(nullable: false),
                    definitionjson = table.Column<string>(nullable: false),
                    intervalseconds = table.Column<int>(nullable: false),
                    timezone = table.Column<string>(maxLength: 100, nullable: false, defaultValue: "UTC"),
                    next_run_at = table.Column<DateTime>(nullable: false),
                    locked_until = table.Column<DateTime>(nullable: true),
                    created_at = table.Column<DateTime>(nullable: false),
                    updated_at = table.Column<DateTime>(nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_iot_workflow", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "iot_workflow_run",
                columns: table => new
                {
                    id = table.Column<long>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    workflowid = table.Column<long>(nullable: false),
                    started_at = table.Column<DateTime>(nullable: false),
                    finished_at = table.Column<DateTime>(nullable: true),
                    status = table.Column<string>(unicode: false, maxLength: 20, nullable: false),
                    condition_result = table.Column<bool>(nullable: true),
                    snapshot_json = table.Column<string>(nullable: true),
                    error_message = table.Column<string>(nullable: true),
                    created_task_id = table.Column<long>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_iot_workflow_run", x => x.id);
                    table.ForeignKey(
                        name: "FK_iot_workflow_run_iot_task_created_task_id",
                        column: x => x.created_task_id,
                        principalTable: "iot_task",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_iot_workflow_run_iot_workflow_workflowid",
                        column: x => x.workflowid,
                        principalTable: "iot_workflow",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "iot_workflow_state",
                columns: table => new
                {
                    workflowid = table.Column<long>(nullable: false),
                    node_key = table.Column<string>(maxLength: 200, nullable: false),
                    last_result = table.Column<bool>(nullable: true),
                    condition_since = table.Column<DateTime>(nullable: true),
                    last_action_at = table.Column<DateTime>(nullable: true),
                    last_sample_id = table.Column<long>(nullable: true),
                    last_sample_value = table.Column<decimal>(type: "numeric(18, 6)", nullable: true),
                    last_sample_at = table.Column<DateTime>(nullable: true),
                    state_json = table.Column<string>(nullable: true),
                    updated_at = table.Column<DateTime>(nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_iot_workflow_state", x => new { x.workflowid, x.node_key });
                    table.ForeignKey(
                        name: "FK_iot_workflow_state_iot_workflow_workflowid",
                        column: x => x.workflowid,
                        principalTable: "iot_workflow",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_iot_task_workflowrunid",
                table: "iot_task",
                column: "workflowrunid");

            migrationBuilder.CreateIndex(
                name: "IX_iot_task_workflow_dedup",
                table: "iot_task",
                columns: new[] { "workflowid", "deviceid", "taskstatusnm" });

            migrationBuilder.CreateIndex(
                name: "IX_iot_sample_device_timestamp",
                table: "iot_sample",
                columns: new[] { "deviceid", "timestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_iot_workflow_due",
                table: "iot_workflow",
                columns: new[] { "enabled", "next_run_at" });

            migrationBuilder.CreateIndex(
                name: "IX_iot_workflow_run_created_task_id",
                table: "iot_workflow_run",
                column: "created_task_id");

            migrationBuilder.CreateIndex(
                name: "IX_iot_workflow_run_workflow_started",
                table: "iot_workflow_run",
                columns: new[] { "workflowid", "started_at" });

            migrationBuilder.AddForeignKey(
                name: "iot_taskworkflow_fk",
                table: "iot_task",
                column: "workflowid",
                principalTable: "iot_workflow",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "iot_taskworkflow_fk",
                table: "iot_task");

            migrationBuilder.DropTable(
                name: "iot_workflow_run");

            migrationBuilder.DropTable(
                name: "iot_workflow_state");

            migrationBuilder.DropTable(
                name: "iot_workflow");

            migrationBuilder.DropIndex(
                name: "IX_iot_task_workflowrunid",
                table: "iot_task");

            migrationBuilder.DropIndex(
                name: "IX_iot_task_workflow_dedup",
                table: "iot_task");

            migrationBuilder.DropIndex(
                name: "IX_iot_sample_device_timestamp",
                table: "iot_sample");

            migrationBuilder.DropColumn(
                name: "workflowid",
                table: "iot_task");

            migrationBuilder.DropColumn(
                name: "workflowrunid",
                table: "iot_task");
        }
    }
}
