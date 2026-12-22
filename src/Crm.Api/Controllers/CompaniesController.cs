using Crm.Api.Data;                             // CrmDbContext
using Crm.Api.Models;                           // Company
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;            // ToListAsync, FindAsync, ExecuteDeleteAsync gibi async metotlar

namespace Crm.Api.Controllers;

[ApiController]
[Route("api/companies")]
// ADIM 2: static liste gitti. DbContext'i constructor'dan istiyoruz (Dependency Injection).
// DbContext "Scoped" kaydedilir: her HTTP isteği kendi DbContext örneğini alır, istek bitince atılır.
// Bu sayede eşzamanlı istekler birbirini bozmaz; eşzamanlılığı veritabanı yönetir.
public class CompaniesController(CrmDbContext db) : ControllerBase
{
    // GET /api/companies
    [HttpGet]
    public async Task<ActionResult<List<Company>>> GetAll(CancellationToken ct)  // ct: istemci bağlantıyı keserse sorgu iptal edilir
    {
        var companies = await db.Companies
            .AsNoTracking()                     // Sadece okuyacağız; değişiklik izlemeye gerek yok (daha hızlı)
            .OrderBy(c => c.Id)                 // SQL: ORDER BY id — sırasız sonuç vermemek için
            .ToListAsync(ct);                   // Sorgu ASIL burada çalışır; await = beklerken thread başka işe döner
        return Ok(companies);                   // 200
    }

    // GET /api/companies/5
    [HttpGet("{id:int}")]
    public async Task<ActionResult<Company>> GetById(int id, CancellationToken ct)
    {
        var company = await db.Companies.FindAsync([id], ct);  // PK ile arama; önce bellekteki izlenen nesnelere bakar
        if (company is null)
            return NotFound();                  // 404
        return Ok(company);                     // 200
    }

    // POST /api/companies
    [HttpPost]
    public async Task<ActionResult<Company>> Create(Company input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Name))
            return BadRequest("Name zorunludur.");  // 400

        var company = new Company
        {
            Name = input.Name.Trim(),
            Industry = input.Industry,
            Phone = input.Phone,
            CreatedAt = DateTime.UtcNow         // Npgsql, UTC olmayan DateTime'ı timestamptz kolonuna yazmayı reddeder
        };

        db.Companies.Add(company);              // Henüz SQL çalışmaz; sadece "eklenecek" olarak işaretlenir
        await db.SaveChangesAsync(ct);          // INSERT burada çalışır; veritabanının ürettiği Id company.Id'ye yazılır

        return CreatedAtAction(nameof(GetById), new { id = company.Id }, company);  // 201 + Location
    }

    // PUT /api/companies/5
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, Company input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Name))
            return BadRequest("Name zorunludur.");

        var company = await db.Companies.FindAsync([id], ct);  // İzlenen (tracked) nesne olarak yüklenir
        if (company is null)
            return NotFound();

        company.Name = input.Name.Trim();       // Değişiklikleri nesneye yapıyoruz;
        company.Industry = input.Industry;      // change tracker hangi alanların değiştiğini fark eder
        company.Phone = input.Phone;

        await db.SaveChangesAsync(ct);          // Sadece değişen kolonlar için UPDATE ... SET çalışır
        return NoContent();                     // 204
    }

    // DELETE /api/companies/5
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        // ExecuteDeleteAsync (EF Core 7+): nesneyi önce yüklemeden doğrudan
        // "DELETE FROM companies WHERE id = @id" çalıştırır ve silinen satır sayısını döner.
        var deleted = await db.Companies
            .Where(c => c.Id == id)
            .ExecuteDeleteAsync(ct);

        if (deleted == 0)
            return NotFound();                  // 404
        return NoContent();                     // 204
    }
}
