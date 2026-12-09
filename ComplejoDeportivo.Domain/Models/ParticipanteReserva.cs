namespace ComplejoDeportivo.Domain;

public partial class ParticipanteReserva
{
    public int ParticipanteReservaId { get; set; }

    public int ReservaId { get; set; }

    public int? ClienteId { get; set; }

    public string? NombreInvitado { get; set; }

    public string? EmailInvitado { get; set; }

    public decimal MontoAsignado { get; set; }

    public bool Pagado { get; set; }
}
