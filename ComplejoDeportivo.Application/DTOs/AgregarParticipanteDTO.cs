using System.ComponentModel.DataAnnotations;

namespace ComplejoDeportivo.Application.DTOs
{
    public class AgregarParticipanteDTO
    {
        public int? ClienteId { get; set; }
        public string? NombreInvitado { get; set; }
        public string? EmailInvitado { get; set; }
        [Range(0, double.MaxValue)]
        public decimal MontoAsignado { get; set; }
    }
}
