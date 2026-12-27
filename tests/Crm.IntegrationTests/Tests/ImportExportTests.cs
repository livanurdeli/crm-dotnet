using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Crm.Application.Common.Spreadsheets;
using Crm.Application.Imports;
using Crm.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Crm.IntegrationTests.Tests;

[Collection(ApiCollection.Name)]
public class ImportExportTests(CrmApiFactory factory) : ApiTestBase(factory)
{
    private static MultipartFormDataContent FileContent(byte[] bytes, string fileName, string contentType)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return new MultipartFormDataContent { { file, "file", fileName } };
    }

    [Fact]
    public async Task ExcelImport_ValidRowsInserted_InvalidRowsReported()
    {
        var rep = await As(Users.Rep1);
        var tax = UniqueTaxNumber();
        var sheet = Factory.Services.GetRequiredService<ISpreadsheet>();
        var xlsx = sheet.Write("Firmalar", CompanyImportColumns.All.Select(h => new SpreadsheetColumn(h)).ToList(),
        [
            ["İçe Aktarılan 1", "Gıda", tax, null, null, "Ayşe", "Yılmaz", null, "ayse@ornek.com", null],
            ["", "Gıda", null, null, null, null, null, null, null, null],                        // ad yok
            ["İçe Aktarılan 2", null, tax, null, null, null, null, null, null, null],             // vergi no dosyada tekrar
            ["İçe Aktarılan 3", null, "123", null, null, "Mehmet", null, null, "bozuk", null]     // 3 hata
        ]);

        var response = await rep.PostAsync("/api/imports/companies",
            FileContent(xlsx, "firmalar.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"));
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var id = (await ReadJson(response)).GetProperty("id").GetInt32();

        // Testte Hangfire sunucusu kapalı: kuyruğa yazılan işi biz çalıştırıyoruz (aynı sınıf, aynı DI)
        using (var scope = Factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<CompanyImportJob>().RunAsync(id, CancellationToken.None);

        var job = await ReadJson(await rep.GetAsync($"/api/imports/{id}"));
        Assert.Equal("Completed", job.GetProperty("status").GetString());
        Assert.Equal((4, 1, 3, 1), (job.GetProperty("totalRows").GetInt32(), job.GetProperty("succeededRows").GetInt32(),
                                    job.GetProperty("failedRows").GetInt32(), job.GetProperty("createdContacts").GetInt32()));
        var errorRows = job.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("row").GetInt32()).Distinct().Order();
        Assert.Equal([3, 4, 5], errorRows);                                     // Excel satır numaraları (başlık = 1)

        var list = await ReadJson(await rep.GetAsync($"/api/companies?search={tax}"));
        var company = Assert.Single(list.GetProperty("items").EnumerateArray());
        Assert.Equal(1, company.GetProperty("contactCount").GetInt32());
    }

    [Fact]
    public async Task NonExcelFile_IsRejected()
    {
        var response = await (await As(Users.Rep1)).PostAsync("/api/imports/companies",
            FileContent("bu bir excel değil"u8.ToArray(), "firmalar.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Export_ContainsOnlyVisibleCompanies()
    {
        var rep2 = await As(Users.Rep2);
        var marker = $"Dışa {Guid.NewGuid():N}"[..16];
        await CreateCompany(rep2, marker);
        await CreateCompany(await As(Users.Rep1), marker);        // Rep2 bunu görmemeli

        var response = await rep2.GetAsync($"/api/companies/export?search={Uri.EscapeDataString(marker)}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var table = Factory.Services.GetRequiredService<ISpreadsheet>().Read(await response.Content.ReadAsStreamAsync(), 100);
        var row = Assert.Single(table.Rows);
        Assert.Equal(marker, table.Get(row, "Firma Adı"));
    }

    [Fact]
    public async Task Attachment_WithFakeExtension_IsRejected_RealPdfAccepted()
    {
        var rep = await As(Users.Rep1);
        var companyId = await CreateCompany(rep);

        var exe = await rep.PostAsync($"/api/companies/{companyId}/attachments", FileContent([0x4D, 0x5A, 0x90, 0x00, 1, 2, 3, 4], "fatura.pdf", "application/pdf"));
        var pdf = await rep.PostAsync($"/api/companies/{companyId}/attachments", FileContent("%PDF-1.4 test"u8.ToArray(), "../../sözleşme.pdf", "text/html"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, exe.StatusCode);
        Assert.Equal(HttpStatusCode.Created, pdf.StatusCode);
        var created = await ReadJson(pdf);
        Assert.Equal("sözleşme.pdf", created.GetProperty("fileName").GetString());
        Assert.Equal("application/pdf", created.GetProperty("contentType").GetString());    // İstemcinin "text/html"i dikkate alınmadı

        var download = await rep.GetAsync($"/api/companies/{companyId}/attachments/{created.GetProperty("id").GetInt32()}");
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("%PDF-1.4 test", await download.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Forbidden,
            (await (await As(Users.Rep2)).GetAsync($"/api/companies/{companyId}/attachments")).StatusCode);
    }
}
