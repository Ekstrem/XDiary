namespace Journal.Api.Events;

using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using Journal.Domain;
using Journal.Domain.Abstraction;
using Journal.Domain.Implementation;
using Journal.InternalContracts;
using XDiary.Contracts;

public static class JournalProjection
{
    public static JournalReadModel? Project(IDomainEvent<IJournal> domainEvent)
    {
        var vos = domainEvent.ChangedValueObjects;
        if (vos is null || vos.Count == 0) return null; // нечего применять (пустой diff)
        var m = new JournalReadModel { Id = domainEvent.Id };
        ApplyVos(m, vos);
        return m;
    }

    // per-field: применяет только поля, которые реально есть в diff (@AR 22:05 §15 п.2).
    public static void ApplyVos(JournalReadModel m, IDictionary<string, IValueObject> vos)
    {
        if (vos.TryGetValue("Root", out var r) && r is IRecordRoot root)
        {
            m.Partners = root.Partners.ToList();
            m.StartedAt = root.StartedAt.ToString("o");
        }
        if (vos.TryGetValue("ClientId", out var c) && c is ClientIdValueObject cv) m.ClientId = cv.Value;
        if (vos.TryGetValue("Place", out var p) && p is PlaceValue pv) m.Place = pv.Value;
        if (vos.TryGetValue("Positions", out var po) && po is PositionsValue pov) m.Positions = pov.Value.ToList();
        if (vos.TryGetValue("Accessories", out var a) && a is AccessoriesValue av) { m.Costumes = av.Costumes.ToList(); m.Toys = av.Toys.ToList(); m.Fantasies = av.Fantasies.ToList(); m.Tags = av.Tags.ToList(); }
        if (vos.TryGetValue("Contraception", out var cn) && cn is ContraceptionValue cnv) { m.Contraceptives = cnv.Contraceptives.ToList(); m.ContraceptiveCount = cnv.ContraceptiveCount; }
        if (vos.TryGetValue("Orgasms", out var o) && o is OrgasmsListValueObject ov) m.Orgasms = ov.Value.Select(x => new OrgasmsReadModel { Participant = x.Participant, Count = x.Count, Types = x.Types.ToList(), Rating = x.Rating }).ToList();
        if (vos.TryGetValue("Origin", out var or) && or is OriginValue orv) { m.Garmin = orv.Garmin; m.GarminId = orv.GarminId; }
        if (vos.TryGetValue("Duration", out var d) && d is DurationValue dv) m.DurationMin = dv.Minutes;
        if (vos.TryGetValue("State", out var s) && s is IntValueObject sv) m.State = sv.Value;
        if (vos.TryGetValue("Deleted", out var del) && del is BoolValueObject dvb) m.Deleted = dvb.Value;
    }
}
