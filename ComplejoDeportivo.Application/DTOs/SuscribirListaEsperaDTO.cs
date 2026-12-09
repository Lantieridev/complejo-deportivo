using System.ComponentModel.DataAnnotations;

namespace ComplejoDeportivo.Application.DTOs
{
    public class SuscribirListaEsperaDTO
    {
        [Required]
        public int ClienteId { get; set; }
        [Required]
        public int CanchaId { get; set; }
        [Required]
        public DateOnly Fecha { get; set; }
        [Required]
        public TimeOnly HoraInicio { get; set; }
        [Required]
        public TimeOnly HoraFin { get; set; }
    }
}
