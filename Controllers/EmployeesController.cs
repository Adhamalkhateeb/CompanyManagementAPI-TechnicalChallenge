using CompanyManagementAPI.Data;
using CompanyManagementAPI.DTOs;
using CompanyManagementAPI.Models;
using CompanyManagementAPI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CompanyManagementAPI.Controllers;

[ApiController, Route("api/[controller]")]
public class EmployeesController(CompanyContext db) : ControllerBase
{
    private IQueryable<Employee> Query() => db.Employees.AsNoTracking();

    [HttpGet]
    public async Task<IActionResult> GetAllEmployees(
        CancellationToken ct,
        [FromQuery] int? pageNumber = null,
        [FromQuery] int? pageSize = null,
        [FromQuery] string sort = "id"
    ) => await List(Query(), pageNumber, pageSize, sort, ct);

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetEmployeeById([FromRoute] int id, CancellationToken ct)
    {
        var employee = await Query()
            .Where(e => e.Id == id)
            .Select(Mapping.Employee)
            .SingleOrDefaultAsync(ct);
        return employee is null ? NotFound() : Ok(employee);
    }

    [HttpPost]
    public async Task<IActionResult> CreateEmployee(EmployeeRequest request, CancellationToken ct)
    {
        var employee = new Employee();
        var error = await Apply(employee, request, ct);
        if (error is not null)
            return error;
        db.Employees.Add(employee);
        error = await Save(ct);
        if (error is not null)
            return error;
        var response = await Query()
            .Where(e => e.Id == employee.Id)
            .Select(Mapping.Employee)
            .SingleAsync(ct);
        return CreatedAtAction(nameof(GetEmployeeById), new { id = employee.Id }, response);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateEmployee(
        [FromRoute] int id,
        EmployeeRequest request,
        CancellationToken ct
    )
    {
        var employee = await db.Employees.FindAsync([id], ct);
        if (employee is null)
            return NotFound();
        var error = await Apply(employee, request, ct);
        if (error is not null)
            return error;
        return await Save(ct) ?? NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteEmployee([FromRoute] int id, CancellationToken ct)
    {
        var employee = await db.Employees.FindAsync([id], ct);
        if (employee is null)
            return NotFound();
        db.Employees.Remove(employee);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("department/{departmentId:int}")]
    public async Task<IActionResult> GetEmployeesByDepartment(
        [FromRoute] int departmentId,
        CancellationToken ct
    )
    {
        if (!await db.Departments.AnyAsync(d => d.Id == departmentId, ct))
            return NotFound();
        return Ok(
            await Query()
                .Where(e => e.DepartmentId == departmentId)
                .OrderBy(e => e.Id)
                .Select(Mapping.Employee)
                .ToListAsync(ct)
        );
    }

    [HttpGet("salary/{salary:decimal}")]
    public async Task<IActionResult> GetEmployeesBySalary(
        [FromRoute] decimal salary,
        CancellationToken ct
    )
    {
        if (salary <= 0)
            return BadRequest(new { message = "Salary must be positive." });
        return Ok(
            await Query()
                .Where(e => e.Salary == salary)
                .OrderBy(e => e.Id)
                .Select(Mapping.Employee)
                .ToListAsync(ct)
        );
    }

    [HttpGet("search/{name?}")]
    public async Task<IActionResult> SearchEmployees(
        [FromRoute] string? name,
        CancellationToken ct
    ) => await Search(name, ct);

    [HttpGet("name/{name:alpha}")]
    public async Task<IActionResult> SearchAlphabeticName(
        [FromRoute] string name,
        CancellationToken ct
    ) => await Search(name, ct);

    [HttpGet("filter")]
    public async Task<IActionResult> FilterEmployees(
        CancellationToken ct,
        [FromQuery] int? departmentId,
        [FromQuery] decimal? minSalary,
        [FromQuery] decimal? maxSalary,
        [FromQuery] int? pageNumber = null,
        [FromQuery] int? pageSize = null,
        [FromQuery] string sort = "id"
    )
    {
        if (departmentId <= 0 || minSalary < 0 || maxSalary < 0 || minSalary > maxSalary)
            return BadRequest(new { message = "Invalid department ID or salary range." });
        if (
            departmentId.HasValue
            && !await db.Departments.AnyAsync(d => d.Id == departmentId.Value, ct)
        )
            return NotFound();
        var query = Query();
        if (departmentId.HasValue)
            query = query.Where(e => e.DepartmentId == departmentId.Value);
        if (minSalary.HasValue)
            query = query.Where(e => e.Salary >= minSalary.Value);
        if (maxSalary.HasValue)
            query = query.Where(e => e.Salary <= maxSalary.Value);
        return await List(query, pageNumber, pageSize, sort, ct);
    }

    private async Task<IActionResult> Search(string? name, CancellationToken ct)
    {
        var query = Query();
        if (!string.IsNullOrWhiteSpace(name))
            query = query.Where(e => e.FullName.Contains(name.Trim()));
        return Ok(await query.OrderBy(e => e.Id).Select(Mapping.Employee).ToListAsync(ct));
    }

    private async Task<IActionResult> List(
        IQueryable<Employee> query,
        int? pageNumber,
        int? pageSize,
        string sort,
        CancellationToken ct
    )
    {
        if (
            pageNumber is < 1 or > 1000000
            || pageSize is < 1 or > 100
            || sort is not ("id" or "salaryAsc" or "salaryDesc")
        )
            return BadRequest(
                new { message = "Invalid pagination or sort. Use id, salaryAsc or salaryDesc." }
            );
        query = sort switch
        {
            "salaryAsc" => query.OrderBy(e => e.Salary).ThenBy(e => e.Id),
            "salaryDesc" => query.OrderByDescending(e => e.Salary).ThenBy(e => e.Id),
            _ => query.OrderBy(e => e.Id),
        };
        if (pageNumber.HasValue || pageSize.HasValue)
        {
            int size = pageSize ?? 20;
            Response.Headers["X-Total-Count"] = (await query.CountAsync(ct)).ToString();
            query = query.Skip(((pageNumber ?? 1) - 1) * size).Take(size);
        }
        return Ok(await query.Select(Mapping.Employee).ToListAsync(ct));
    }

    private async Task<IActionResult?> Apply(
        Employee employee,
        EmployeeRequest request,
        CancellationToken ct
    )
    {
        if (!await db.Departments.AnyAsync(d => d.Id == request.DepartmentId, ct))
            return BadRequest(new { message = "Invalid DepartmentId." });
        var email = request.Email.Trim();
        if (await db.Employees.AnyAsync(e => e.Email == email && e.Id != employee.Id, ct))
            return Conflict(new { message = "Email already exists." });
        employee.FullName = request.FullName.Trim();
        employee.Email = email;
        employee.Salary = request.Salary;
        employee.HireDate = request.HireDate!.Value;
        employee.DepartmentId = request.DepartmentId;
        return null;
    }

    private async Task<IActionResult?> Save(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return null;
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = "Error saving employee: " + ex.Message });
        }
    }
}
