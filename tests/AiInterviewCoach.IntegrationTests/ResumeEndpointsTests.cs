using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using AiInterviewCoach.Application.Features.Candidates.DTOs;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace AiInterviewCoach.IntegrationTests;

public class ResumeEndpointsTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public ResumeEndpointsTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task PostResume_WithoutAuthentication_ReturnsUnauthorized()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(new byte[] { 1, 2, 3 }), "file", "test.pdf");

        var response = await client.PostAsync("/api/candidates/resume", content);

        Assert.True(
            response.StatusCode == HttpStatusCode.Unauthorized ||
            response.StatusCode == HttpStatusCode.Redirect ||
            response.StatusCode == HttpStatusCode.Found,
            $"Expected 401 or Redirect to /login, but got {response.StatusCode}");
    }

    [Fact]
    public async Task PostResume_WithInvalidExtension_ReturnsBadRequest()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var email = $"resumetester_{Guid.NewGuid():N}@example.com";
        var loginResponse = await client.PostAsync("/api/auth/login", new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("email", email)
        }));
        var cookieHeader = loginResponse.Headers.GetValues("Set-Cookie").First();

        var authClient = _factory.CreateClient();
        authClient.DefaultRequestHeaders.Add("Cookie", cookieHeader);

        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(new byte[] { 1, 2, 3 }), "file", "malicious.exe");

        var response = await authClient.PostAsync("/api/candidates/resume", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PostAndGetResume_WithValidDocx_SucceedsAndUpdatesProfile()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        // 1. Authenticate candidate
        var email = $"candidate_resume_{Guid.NewGuid():N}@example.com";
        var loginResponse = await client.PostAsync("/api/auth/login", new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("email", email)
        }));
        var cookieHeader = loginResponse.Headers.GetValues("Set-Cookie").First();

        var authClient = _factory.CreateClient();
        authClient.DefaultRequestHeaders.Add("Cookie", cookieHeader);

        // 2. Create valid docx in-memory
        byte[] docxBytes;
        using (var mem = new MemoryStream())
        {
            using (var archive = new ZipArchive(mem, ZipArchiveMode.Create, leaveOpen: true))
            {
                var entry = archive.CreateEntry("word/document.xml");
                using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
                var xml = """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
                    <w:body>
                        <w:p><w:r><w:t>Morgan Vance</w:t></w:r></w:p>
                        <w:p><w:r><w:t>Email: morgan.vance@resume.org</w:t></w:r></w:p>
                        <w:p><w:r><w:t>Senior Cloud Architect with 9 years experience in C#, .NET, Docker, and Kubernetes.</w:t></w:r></w:p>
                    </w:body>
                </w:document>
                """;
                await writer.WriteAsync(xml);
            }
            docxBytes = mem.ToArray();
        }

        // 3. POST /api/candidates/resume
        using var formData = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(docxBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.wordprocessingml.document");
        formData.Add(fileContent, "file", "Morgan_Resume.docx");

        var uploadResponse = await authClient.PostAsync("/api/candidates/resume", formData);
        Assert.Equal(HttpStatusCode.OK, uploadResponse.StatusCode);

        var uploadResult = await uploadResponse.Content.ReadFromJsonAsync<UploadResumeResultDto>();
        Assert.NotNull(uploadResult);
        Assert.Equal("Morgan_Resume.docx", uploadResult.FileName);
        Assert.NotNull(uploadResult.UpdatedProfile);
        Assert.Equal(email, uploadResult.UpdatedProfile.VerifiedEmail);

        // 4. GET /api/candidates/resume
        var getResumeResponse = await authClient.GetAsync("/api/candidates/resume");
        Assert.Equal(HttpStatusCode.OK, getResumeResponse.StatusCode);

        var resumeDto = await getResumeResponse.Content.ReadFromJsonAsync<ResumeDto>();
        Assert.NotNull(resumeDto);
        Assert.Equal("Morgan_Resume.docx", resumeDto.FileName);
        Assert.Equal(docxBytes.Length, resumeDto.FileSizeBytes);
    }
}
