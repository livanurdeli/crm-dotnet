using Crm.Api.Models;                           // Company sınıfını kullanabilmek için
using Microsoft.AspNetCore.Mvc;                 // ControllerBase, [HttpGet] vb. attribute'lar buradan gelir

namespace Crm.Api.Controllers;

[ApiController]                                 // Otomatik model doğrulama, [FromBody] çıkarımı ve 400 cevapları sağlar
[Route("api/companies")]                        // Bu controller'daki tüm endpoint'ler /api/companies altında
public class CompaniesController : ControllerBase   // ControllerBase: View'sız (sadece API) controller temel sınıfı
{
    // ADIM 1: Veriler bellekte, static bir listede duruyor.
    // static = tüm isteklerde aynı liste paylaşılır (controller her istekte yeniden oluşturulur, liste oluşturulmaz).
    // DİKKAT: Uygulama kapanınca veriler kaybolur ve List<T> thread-safe değildir (bkz. "Düşün" sorusu).
    private static readonly List<Company> Companies = new();
    private static int _nextId = 1;             // Sıradaki Id; veritabanındaki "auto increment"in taklidi
    private static readonly Lock Sync = new();  // Aynı anda gelen istekler listeyi bozmasın diye kilit (C# 13+ Lock tipi)

    // GET /api/companies  → tüm firmaları listeler
    [HttpGet]
    public ActionResult<IEnumerable<Company>> GetAll()
    {
        lock (Sync)                             // Okurken başka bir istek listeyi değiştirmesin
        {
            return Ok(Companies.ToList());      // 200 OK + listenin kopyası (kilit dışına canlı liste sızmasın)
        }
    }

    // GET /api/companies/5  → tek firma getirir
    [HttpGet("{id:int}")]                       // {id:int} = route parametresi, sadece tam sayıyla eşleşir
    public ActionResult<Company> GetById(int id)  // id, URL'den otomatik bağlanır (model binding)
    {
        lock (Sync)
        {
            var company = Companies.FirstOrDefault(c => c.Id == id);   // Bulamazsa null döner
            if (company is null)
                return NotFound();              // 404 Not Found
            return Ok(company);                 // 200 OK + firma
        }
    }

    // POST /api/companies  → yeni firma oluşturur
    [HttpPost]
    public ActionResult<Company> Create(Company input)   // [ApiController] sayesinde gövde (JSON) otomatik okunur
    {
        if (string.IsNullOrWhiteSpace(input.Name))       // Basit doğrulama; Adım 4'te FluentValidation'a geçeceğiz
            return BadRequest("Name zorunludur.");      // 400 Bad Request

        var company = new Company               // İstemcinin gönderdiği Id/CreatedAt'e güvenmiyoruz, kendimiz atıyoruz
        {
            Name = input.Name.Trim(),
            Industry = input.Industry,
            Phone = input.Phone,
            CreatedAt = DateTime.UtcNow         // Zamanı hep UTC tut, gösterirken yerel saate çevir
        };

        lock (Sync)
        {
            company.Id = _nextId++;             // Id ata ve sayacı artır (kilit içinde, iki istek aynı Id'yi almasın)
            Companies.Add(company);
        }

        // 201 Created + Location başlığı (/api/companies/{id}) + oluşturulan kayıt
        return CreatedAtAction(nameof(GetById), new { id = company.Id }, company);
    }

    // PUT /api/companies/5  → firmayı tamamen günceller
    [HttpPut("{id:int}")]
    public IActionResult Update(int id, Company input)
    {
        if (string.IsNullOrWhiteSpace(input.Name))
            return BadRequest("Name zorunludur.");

        lock (Sync)
        {
            var company = Companies.FirstOrDefault(c => c.Id == id);
            if (company is null)
                return NotFound();              // Güncellenecek kayıt yoksa 404

            company.Name = input.Name.Trim();   // Sadece değişebilir alanları güncelliyoruz (Id ve CreatedAt sabit)
            company.Industry = input.Industry;
            company.Phone = input.Phone;
        }

        return NoContent();                     // 204 No Content: başarılı ama gövde yok
    }

    // DELETE /api/companies/5  → firmayı siler
    [HttpDelete("{id:int}")]
    public IActionResult Delete(int id)
    {
        lock (Sync)
        {
            var removed = Companies.RemoveAll(c => c.Id == id);   // Silinen eleman sayısını döner
            if (removed == 0)
                return NotFound();              // Silinecek bir şey yoksa 404
        }

        return NoContent();                     // 204 No Content
    }
}
