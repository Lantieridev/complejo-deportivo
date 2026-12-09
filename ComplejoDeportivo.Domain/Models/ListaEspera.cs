using System;

namespace ComplejoDeportivo.Domain;

public partial class ListaEspera
{
    public int ListaEsperaId { get; set; }

    public int ClienteId { get; set; }

    public int CanchaId { get; set; }

    public DateOnly Fecha { get; set; }

    public TimeOnly HoraInicio { get; set; }

    public TimeOnly HoraFin { get; set; }

    public bool Notificado { get; set; }

    public DateTime FechaCreacion { get; set; }
}
