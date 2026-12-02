namespace Analytics.Api.Precompute;
public sealed class JournalRecord
{
    public Guid Id { get; set; }
    public Guid? ClientId { get; set; }
    public string StartedAt { get; set; } = string.Empty;
    public int DurationMin { get; set; }
    public List<OrgasmDto> Orgasms { get; set; } = new();
    public List<string> Positions { get; set; } = new();
    public List<string> Fantasies { get; set; } = new();
    public string Place { get; set; } = string.Empty;
    public List<string> Partners { get; set; } = new();
}
