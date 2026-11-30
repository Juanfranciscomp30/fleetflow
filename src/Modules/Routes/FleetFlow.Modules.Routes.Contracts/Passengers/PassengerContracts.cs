namespace FleetFlow.Modules.Routes.Contracts.Passengers;

public sealed record SavePassengerRequest(string? FullName, Guid StopId);

public sealed record PassengerDto(Guid Id, Guid RouteId, string FullName, Guid StopId, int StopOrder, string StopName);
