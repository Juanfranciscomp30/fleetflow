using FleetFlow.Modules.Incidents.Contracts;
using FleetFlow.Modules.Incidents.Domain;

namespace FleetFlow.Modules.Incidents.UnitTests;

/// <summary>Spec 005 · CA-5. Máquina de estados de la incidencia.</summary>
public sealed class IncidentStateMachineTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    public static TheoryData<IncidentStatus, IncidentStatus, bool> AllTransitions()
    {
        var allowed = new HashSet<(IncidentStatus, IncidentStatus)>
        {
            (IncidentStatus.Open, IncidentStatus.InProgress),
            (IncidentStatus.Open, IncidentStatus.Closed),
            (IncidentStatus.InProgress, IncidentStatus.Resolved),
            (IncidentStatus.Resolved, IncidentStatus.Closed),
            (IncidentStatus.Resolved, IncidentStatus.InProgress),
        };

        var data = new TheoryData<IncidentStatus, IncidentStatus, bool>();
        foreach (var from in Enum.GetValues<IncidentStatus>())
        {
            foreach (var to in Enum.GetValues<IncidentStatus>())
            {
                data.Add(from, to, allowed.Contains((from, to)));
            }
        }

        return data;
    }

    [Fact]
    public void CA5_una_incidencia_reportada_empieza_abierta_y_sin_historial()
    {
        var incident = NewIncident();

        Assert.Equal(IncidentStatus.Open, incident.Status);
        Assert.Empty(incident.History);
        Assert.Equal("driver-1", incident.ReportedBy);
        Assert.Equal(Now, incident.ReportedAt);
    }

    [Theory]
    [MemberData(nameof(AllTransitions))]
    public void CA5_solo_se_permiten_las_transiciones_de_la_spec(IncidentStatus from, IncidentStatus to, bool expectedAllowed)
    {
        var incident = IncidentIn(from);
        var historyBefore = incident.History.Count;

        var outcome = incident.ChangeStatus(to, "comentario", "office-1", Now.AddHours(1));

        Assert.Equal(expectedAllowed ? TransitionOutcome.Ok : TransitionOutcome.InvalidTransition, outcome);
        Assert.Equal(expectedAllowed ? to : from, incident.Status);
        Assert.Equal(historyBefore + (expectedAllowed ? 1 : 0), incident.History.Count);
        Assert.Equal(expectedAllowed, Incident.AllowedTransitionsFrom(from).Contains(to));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void CA5_pasar_a_resuelta_exige_comentario(string? comment)
    {
        var incident = IncidentIn(IncidentStatus.InProgress);

        var outcome = incident.ChangeStatus(IncidentStatus.Resolved, comment, "office-1", Now);

        Assert.Equal(TransitionOutcome.CommentRequired, outcome);
        Assert.Equal(IncidentStatus.InProgress, incident.Status);
    }

    [Fact]
    public void CA5_cada_cambio_queda_en_el_historial_con_quien_cuando_y_comentario()
    {
        var incident = NewIncident();

        incident.ChangeStatus(IncidentStatus.InProgress, null, "office-1", Now.AddMinutes(5));
        incident.ChangeStatus(IncidentStatus.Resolved, "  Cambiada la rueda  ", "office-2", Now.AddMinutes(30));

        Assert.Collection(
            incident.History,
            first =>
            {
                Assert.Equal((IncidentStatus.Open, IncidentStatus.InProgress), (first.From, first.To));
                Assert.Equal("office-1", first.ChangedBy);
                Assert.Equal(Now.AddMinutes(5), first.ChangedAt);
                Assert.Null(first.Comment);
            },
            second =>
            {
                Assert.Equal((IncidentStatus.InProgress, IncidentStatus.Resolved), (second.From, second.To));
                Assert.Equal("office-2", second.ChangedBy);
                Assert.Equal("Cambiada la rueda", second.Comment);
            });
    }

    [Fact]
    public void CA5_cerrada_es_un_estado_final()
    {
        Assert.Empty(Incident.AllowedTransitionsFrom(IncidentStatus.Closed));
    }

    private static Incident NewIncident() =>
        Incident.Report(Guid.NewGuid(), IncidentType.Breakdown, "Pinchazo", null, Guid.NewGuid(), null, "driver-1", Now);

    /// <summary>Lleva una incidencia nueva al estado pedido por un camino válido.</summary>
    private static Incident IncidentIn(IncidentStatus status)
    {
        var incident = NewIncident();
        IncidentStatus[] path = status switch
        {
            IncidentStatus.Open => [],
            IncidentStatus.InProgress => [IncidentStatus.InProgress],
            IncidentStatus.Resolved => [IncidentStatus.InProgress, IncidentStatus.Resolved],
            IncidentStatus.Closed => [IncidentStatus.Closed],
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };

        foreach (var step in path)
        {
            Assert.Equal(TransitionOutcome.Ok, incident.ChangeStatus(step, "paso previo", "setup", Now));
        }

        return incident;
    }
}
