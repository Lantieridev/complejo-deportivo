using System.ComponentModel.DataAnnotations;

namespace ComplejoDeportivo.Application.DTOs
{
    public class ConfirmarPagoDTO
    {
        [Range(0.01, double.MaxValue)]
        public decimal Monto { get; set; }
        [Required]
        public string Metodo { get; set; } = string.Empty;
        public string? ReferenciaExterna { get; set; }
    }
}
