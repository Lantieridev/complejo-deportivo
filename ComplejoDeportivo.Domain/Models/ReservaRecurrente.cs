using System;

namespace ComplejoDeportivo.Domain;

public partial class ReservaRecurrente
{
    public int ReservaRecurrenteId { get; set; }

    public int ClienteId { get; set; }

    public int CanchaId { get; set; }

    public int DiaSemana { get; set; }

    public TimeOnly HoraInicio { get; set; }

    public TimeOnly HoraFin { get; set; }

    public DateOnly FechaInicio { get; set; }

    public DateOnly FechaFin { get; set; }

    public bool Activa { get; set; }

    public DateTime FechaCreacion { get; set; }
}
