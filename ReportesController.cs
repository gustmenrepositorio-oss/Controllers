using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaReportesWeb.Data;
using SistemaReportesWeb.Models;
using SistemaReportesWeb.Services;
using System.Linq;
using System.Threading.Tasks;

namespace SistemaReportesWeb.Controllers
{
    public class ReportesController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IExcelExportService _excelService;

        public ReportesController(ApplicationDbContext context, IExcelExportService excelService)
        {
            _context = context;
            _excelService = excelService;
        }

        // 📊 VISTA PRINCIPAL
        public async Task<IActionResult> Index()
        {
            var reportes = await _context.ReportesDiarios
                .Include(r => r.Usuario)
                .Include(r => r.Localidad)
                .Include(r => r.PeticionServicio) // ✅ INCLUIR PETICIÓN RELACIONADA
                .AsNoTracking()
                .OrderByDescending(r => r.FechaReporte)
                .ToListAsync();

            return View(reportes);
        }

        public IActionResult NuevoReporte(int? peticionId = null)
        {
            // Si viene de una petición, cargar datos automáticamente
            if (peticionId.HasValue)
            {
                ViewBag.PeticionId = peticionId;
            }
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GuardarReporte(Reporte reporte)
        {
            try
            {
                Console.WriteLine("🔍 INTENTANDO GUARDAR REPORTE...");

                if (ModelState.IsValid)
                {
                    // ✅ CORRECCIÓN: Asignar valores para campos REQUERIDOS
                    reporte.UsuarioId = 1;
                    reporte.FechaReporte = DateTime.Now;

                    // ✅ SOLUCIÓN CRÍTICA: Asignar valores para campos NOT NULL
                    reporte.ActividadRealizada = reporte.DescripcionAdicional ?? "Reporte técnico - " + DateTime.Now.ToString("dd/MM/yyyy HH:mm");
                    reporte.TipoActividad = "OTROS"; // Valor por defecto del ENUM

                    _context.ReportesDiarios.Add(reporte);
                    await _context.SaveChangesAsync();

                    Console.WriteLine("✅ REPORTE GUARDADO EXITOSAMENTE");

                    // Si el reporte está vinculado a una petición, actualizar estado
                    if (reporte.PeticionServicioId.HasValue)
                    {
                        var peticion = await _context.PeticionesServicio.FindAsync(reporte.PeticionServicioId.Value);
                        if (peticion != null)
                        {
                            peticion.Estado = "EN_PROCESO";
                            await _context.SaveChangesAsync();
                        }
                    }

                    return Json(new { success = true, message = "¡Reporte guardado!" });
                }

                var errors = ModelState.Values.SelectMany(v => v.Errors)
                                    .Select(e => e.ErrorMessage)
                                    .ToList();

                Console.WriteLine($"❌ ERRORES: {string.Join(", ", errors)}");
                return Json(new { success = false, message = "Error validación", errors });

            }
            catch (Exception ex)
            {
                Console.WriteLine($"💥 ERROR: {ex.Message}");
                return Json(new { success = false, message = ex.Message });
            }
        }

        // 🔧 MÉTODOS PARA CARGAR DATOS EN FORMULARIO
        [HttpGet]
        public async Task<JsonResult> ObtenerLocalidadesPorTipo(string tipo)
        {
            try
            {
                // Convertir el tipo string a int
                int tipoId = tipo.ToUpper() switch
                {
                    "HOSPITAL" => 1,
                    "AMBULATORIO" => 2,
                    "OFICINA ADM" => 3,
                    "ALL" => 0, // ✅ NUEVO: Para obtener todas las localidades
                    _ => 0
                };

                if (tipoId == 0)
                {
                    // Obtener todas las localidades activas
                    var localidades = await _context.Localidades
                        .Where(l => l.Activo)
                        .Select(l => new {
                            id = l.Id,
                            nombre = l.Nombre
                        })
                        .ToListAsync();

                    return Json(localidades);
                }

                var localidadesFiltradas = await _context.Localidades
                    .Where(l => l.Activo && l.TipoLocalidadId == tipoId)
                    .Select(l => new {
                        id = l.Id,
                        nombre = l.Nombre
                    })
                    .ToListAsync();

                return Json(localidadesFiltradas);
            }
            catch (Exception ex)
            {
                return Json(new { error = ex.Message });
            }
        }

        [HttpGet]
        public async Task<JsonResult> ObtenerCriteriosPorTipo(string tipoActividad)
        {
            try
            {
                Console.WriteLine($"🔧 Buscando criterios para tipo: {tipoActividad}");

                // Mapear el tipo de actividad al código correspondiente (USANDO LA MISMA LÓGICA)
                string codigoFiltro = tipoActividad?.ToUpper() switch
                {
                    "CONSUMIBLE" => "C",
                    "HARDWARE" => "H",
                    "PERIFERICOS" => "P",
                    "REDES_Y_TELEFONIA" => "R",
                    "SOFTWARE" => "S",
                    "OTROS" => "O",
                    _ => "X" // Valor que no coincidirá
                };

                Console.WriteLine($"🔍 Filtrando por código: '{codigoFiltro}'");

                var criterios = await _context.CriteriosReparacion
                    .Where(c => c.Activo && c.Codigo.StartsWith(codigoFiltro))
                    .Select(c => new {
                        id = c.Id,
                        codigo = c.Codigo,
                        descripcion = c.Descripcion
                    })
                    .OrderBy(c => c.codigo)
                    .ToListAsync();

                Console.WriteLine($"✅ Encontrados {criterios.Count} criterios para {tipoActividad}");
                return Json(criterios);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error cargando criterios por tipo: {ex.Message}");
                return Json(new { error = ex.Message });
            }
        }

        // ✅ MÉTODO PRUEBA EXCEL
        public IActionResult DescargarExcelPrueba()
        {
            try
            {
                var bytes = _excelService.GenerarExcelPrueba();
                return File(bytes,
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    "PRUEBA_SISTEMA_EXCEL.xlsx");
            }
            catch (Exception ex)
            {
                return Content($"<h1>Error Excel: {ex.Message}</h1>", "text/html");
            }
        }

        // ✅ MÉTODO MATRIZ COMPLETA
        public IActionResult ExportarMatrizCompleta(int mes, int año)
        {
            try
            {
                var bytes = _excelService.ExportMatrizCompleta(mes, año);
                return File(bytes,
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    $"MATRIZ_COMPLETA_{mes}_{año}.xlsx");
            }
            catch (Exception ex)
            {
                return Content($"<h1>Error: {ex.Message}</h1>", "text/html");
            }
        }

        // ✅ MÉTODO REPORTES DIARIOS
        public IActionResult ExportarReportesDiarios()
        {
            try
            {
                // Obtener reportes de la base de datos
                var reportes = _context.ReportesDiarios
                    .Include(r => r.Localidad)
                    .Include(r => r.Usuario)
                    .AsNoTracking()
                    .ToList();

                var bytes = _excelService.ExportReportesToExcel(reportes);
                return File(bytes,
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    $"REPORTES_DIARIOS_{DateTime.Now:ddMMyyyy}.xlsx");
            }
            catch (Exception ex)
            {
                return Content($"<h1>Error: {ex.Message}</h1>", "text/html");
            }
        }

        // ✅ NUEVO: EXPORTAR MATRIZ POR TÉCNICOS
        public IActionResult ExportarMatrizTecnicos(int mes, int año)
        {
            try
            {
                var bytes = _excelService.ExportarMatrizTecnicosGeneral(mes, año);
                return File(bytes,
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    $"MATRIZ_TECNICOS_{mes}_{año}.xlsx");
            }
            catch (Exception ex)
            {
                return Content($"<h1>Error: {ex.Message}</h1>", "text/html");
            }
        }

        // ✅ NUEVO: EXPORTAR MATRIZ POR LOCALIDADES
        public IActionResult ExportarMatrizLocalidades(int mes, int año)
        {
            try
            {
                var bytes = _excelService.ExportarMatrizLocalidadesGeneral(mes, año);
                return File(bytes,
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    $"MATRIZ_LOCALIDADES_{mes}_{año}.xlsx");
            }
            catch (Exception ex)
            {
                return Content($"<h1>Error: {ex.Message}</h1>", "text/html");
            }
        }

        // ✅ NUEVO: EXPORTAR MATRIZ POR TIPOS Y LOCALIDAD
        public IActionResult ExportarMatrizTiposLocalidad(int mes, int año)
        {
            try
            {
                var bytes = _excelService.ExportarMatrizTiposLocalidad(mes, año);
                return File(bytes,
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    $"MATRIZ_TIPOS_LOCALIDAD_{mes}_{año}.xlsx");
            }
            catch (Exception ex)
            {
                return Content($"<h1>Error: {ex.Message}</h1>", "text/html");
            }
        }

        // 📊 VISTA PARA PROBAR LOS BOTONES EXCEL
        public IActionResult PruebaExcel()
        {
            return View();
        }

        // API: Obtener peticiones activas para combobox
        [HttpGet]
        public async Task<JsonResult> ObtenerPeticionesActivas()
        {
            var peticiones = await _context.PeticionesServicio
                .Where(p => p.Estado == "PENDIENTE" || p.Estado == "EN_PROCESO")
                .Select(p => new {
                    id = p.Id,
                    titulo = p.Titulo,
                    localidad = p.Localidad.Nombre
                })
                .OrderByDescending(p => p.id)
                .ToListAsync();

            return Json(peticiones);
        }

        // API: Obtener datos de petición específica
        [HttpGet]
        public async Task<JsonResult> ObtenerPeticion(int id)
        {
            var peticion = await _context.PeticionesServicio
                .Include(p => p.Localidad)
                .Where(p => p.Id == id)
                .Select(p => new {
                    id = p.Id,
                    titulo = p.Titulo,
                    descripcion = p.Descripcion,
                    tipoServicio = p.TipoServicio,
                    localidadId = p.LocalidadId,
                    localidadNombre = p.Localidad.Nombre
                })
                .FirstOrDefaultAsync();

            return Json(peticion);
        }
    }
}