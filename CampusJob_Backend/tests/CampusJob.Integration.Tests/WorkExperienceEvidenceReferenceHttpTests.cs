using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Integrations.Cloudinary;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CampusJob.Integration.Tests;

public partial class WorkExperienceEndpointTests
{
    [ApplicationMySqlTheory]
    [InlineData("valid")]
    [InlineData("https://images.unsplash.com/photo-demo")]
    [InlineData("campusjob/evidence/evidence_exp1_cert.jpg")]
    [InlineData("campusjob/evidence/missing.pdf")]
    public async Task EvidenceAccessUsesProtectedStorageAndNeverSubstitutesDemoImages(string reference)
    {
        var data = await database.SeedAsync();
        long experienceId, evidenceId, applicationId; string recruiter;
        await using (var db = database.Context())
        {
            recruiter = (await db.Jobs.FindAsync(data.JobId))!.RecruiterId;
            var experience = JobSeekerWorkExperience.Create(data.Owner,"Role","Org",EmploymentType.PartTime,Start,null,true,null,null,DateTime.UtcNow);
            db.JobSeekerWorkExperiences.Add(experience); await db.SaveChangesAsync(); experienceId=experience.Id;
            if(reference=="valid") reference="https://res.cloudinary.com/test-cloud/image/authenticated/campusjob/work-experience-evidence/"+
                Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(data.Owner))).ToLowerInvariant()+"/"+experienceId+"/"+new string('a',32)+".png";
            var evidence = new JobSeekerWorkExperienceEvidence { WorkExperienceId=experienceId,StorageReference=reference,OriginalFileName="proof.png",ContentType="image/png",UploadedAtUtc=DateTime.UtcNow };
            var application = new CampusJob.Domain.Entities.Application { JobId=data.JobId,JobTimeSlotId=data.FirstShift,JobSeekerId=data.Owner };
            db.WorkExperienceEvidence.Add(evidence); db.Applications.Add(application); await db.SaveChangesAsync();
            evidenceId=evidence.Id;applicationId=application.Id;
        }
        using var transport = new HttpClient();
        var storage = new CloudinaryWorkExperienceEvidenceStorage(Options.Create(new CloudinaryCvStorageOptions
            {CloudName="test-cloud",ApiKey="test-key",ApiSecret="dummy-secret"}),new Clock(),transport,NullLogger<CloudinaryWorkExperienceEvidenceStorage>.Instance);
        await using var app = await HostAsync(storage);
        using var owner = Client(app,data.Owner); using var employer = Client(app,recruiter,"RECRUITER");
        var ownerPath=$"{Route}/{experienceId}/evidence/{evidenceId}/access";
        var recruiterPath=$"/api/jobs/{data.JobId}/applications/{applicationId}/work-experiences/{experienceId}/evidence/{evidenceId}/access";
        foreach(var (client,path) in new[]{(owner,ownerPath),(employer,recruiterPath)})
        {
            using var response=await client.GetAsync(path); var body=await response.Content.ReadAsStringAsync();
            var valid=reference.StartsWith("https://res.cloudinary.com/",StringComparison.Ordinal);
            Assert.Equal(valid?HttpStatusCode.OK:HttpStatusCode.Conflict,response.StatusCode);
            using var json=JsonDocument.Parse(body);
            if(valid) Assert.Contains("signature=",json.RootElement.GetProperty("accessUrl").GetString());
            else { Assert.Equal(2056,json.RootElement.GetProperty("Code").GetInt32()); Assert.False(json.RootElement.TryGetProperty("accessUrl",out _)); }
            Assert.DoesNotContain("unsplash",body,StringComparison.OrdinalIgnoreCase);
        }
        using var stranger = Client(app,"other-recruiter","RECRUITER");
        Assert.Equal(HttpStatusCode.Forbidden,(await stranger.GetAsync(recruiterPath)).StatusCode);
        await using var verify=database.Context();
        Assert.Equal(reference,(await verify.WorkExperienceEvidence.FindAsync(evidenceId))!.StorageReference);
    }
}
