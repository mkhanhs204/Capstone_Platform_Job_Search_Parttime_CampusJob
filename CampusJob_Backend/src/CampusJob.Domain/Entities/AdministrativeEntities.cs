using NetTopologySuite.Geometries;

namespace CampusJob.Domain.Entities;

public class AdminProvince
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsMajor { get; set; } = false;

    public ICollection<AdminWard> Wards { get; set; } = new List<AdminWard>();
    public ICollection<LegacyDistrict> LegacyDistricts { get; set; } = new List<LegacyDistrict>();
    public ICollection<Campus> Campuses { get; set; } = new List<Campus>();
}

public class AdminWard
{
    public string Code { get; set; } = string.Empty;
    public string ProvinceCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? BoundaryGeoJson { get; set; }
    public Point? LabelPoint { get; set; }

    public AdminProvince Province { get; set; } = null!;
    public ICollection<WardLegacyDistrict> LegacyDistrictMappings { get; set; } = new List<WardLegacyDistrict>();
}

public class LegacyDistrict
{
    public string Code { get; set; } = string.Empty;
    public string ProvinceCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? BoundaryGeoJson { get; set; }
    public Point? LabelPoint { get; set; }

    public AdminProvince Province { get; set; } = null!;
    public ICollection<WardLegacyDistrict> WardMappings { get; set; } = new List<WardLegacyDistrict>();
}

public class WardLegacyDistrict
{
    public string WardCode { get; set; } = string.Empty;
    public string LegacyDistrictCode { get; set; } = string.Empty;
    public bool IsPrimary { get; set; } = false;

    public AdminWard Ward { get; set; } = null!;
    public LegacyDistrict LegacyDistrict { get; set; } = null!;
}

public class Campus
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string UniversityName { get; set; } = string.Empty;
    public string CampusName { get; set; } = string.Empty;
    public string ShortLabel { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string ProvinceCode { get; set; } = string.Empty;
    public string? WardCode { get; set; }
    public string? LegacyDistrictCode { get; set; }
    public Point Location { get; set; } = null!;
    public bool IsActive { get; set; } = true;

    public AdminProvince Province { get; set; } = null!;
}
