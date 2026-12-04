using CompanyManagementAPI.Data;
using CompanyManagementAPI.DTOs;
using CompanyManagementAPI.Models;
using CompanyManagementAPI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CompanyManagementAPI.Controllers;

[ApiController, Route("api/[controller]")]
public class DepartmentsController(CompanyContext db) : ControllerBase
{
    private IQueryable<Department> Query() =>
        db.Departments.AsNoTracking().Include(d => d.Employees);

    [HttpGet]
    public async Task<IActionResult> GetAllDepartments(CancellationToken ct) =>
        Ok((await Query().OrderBy(d => d.Id).ToListAsync(ct)).Select(Mapping.Department));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetDepartmentById([FromRoute] int id, CancellationToken ct)
    {
        var department = await Query().SingleOrDefaultAsync(d => d.Id == id, ct);
        return department is null ? NotFound() : Ok(Mapping.Department(department));
    }

    [HttpPost]
    public async Task<IActionResult> CreateDepartment(
        DepartmentRequest request,
        CancellationToken ct
    )
    {
        var department = new Department { CreatedAt = DateTime.UtcNow };
        Apply(department, request);
        db.Departments.Add(department);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(
            nameof(GetDepartmentById),
            new { id = department.Id },
            Mapping.Department(department)
        );
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateDepartment(
        [FromRoute] int id,
        DepartmentRequest request,
        CancellationToken ct
    )
    {
        var department = await db.Departments.FindAsync([id], ct);
        if (department is null)
            return NotFound();
        Apply(department, request);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteDepartment([FromRoute] int id, CancellationToken ct)
    {
        var department = await db.Departments.FindAsync([id], ct);
        if (department is null)
            return NotFound();
        if (await db.Employees.AnyAsync(e => e.DepartmentId == id, ct))
            return Occupied();
        db.Departments.Remove(department);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 547 })
        {
            return Occupied();
        }
        return NoContent();
    }

    [HttpGet("{departmentId:int}/employees")]
    public async Task<IActionResult> GetDepartmentEmployees(
        [FromRoute] int departmentId,
        CancellationToken ct
    )
    {
        if (!await db.Departments.AnyAsync(d => d.Id == departmentId, ct))
            return NotFound();
        return Ok(
            await db
                .Employees.AsNoTracking()
                .Where(e => e.DepartmentId == departmentId)
                .OrderBy(e => e.Id)
                .Select(Mapping.Employee)
                .ToListAsync(ct)
        );
    }

    [HttpGet("{departmentId:int}/employees/{employeeId:int}")]
    public async Task<IActionResult> GetEmployeeInDepartment(
        [FromRoute] int departmentId,
        [FromRoute] int employeeId,
        CancellationToken ct
    )
    {
        var employee = await db
            .Employees.AsNoTracking()
            .Where(e => e.DepartmentId == departmentId && e.Id == employeeId)
            .Select(Mapping.Employee)
            .SingleOrDefaultAsync(ct);
        return employee is null ? NotFound() : Ok(employee);
    }

    private IActionResult Occupied() =>
        Conflict(new { message = "Department contains employees. Move or delete them first." });

    private static void Apply(Department department, DepartmentRequest request)
    {
        department.Name = request.Name.Trim();
        department.Description = request.Description?.Trim() ?? string.Empty;
        department.Location = request.Location?.Trim() ?? string.Empty;
    }
}
