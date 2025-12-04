using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaReportesWeb.Data;
using SistemaReportesWeb.Models;
using System.Linq;
using System.Threading.Tasks;

namespace SistemaReportesWeb.Controllers
{
    public class PeticionesController : Controller
    {
        private readonly ApplicationDbContext _context;

        public PeticionesController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: Lista de peticiones
        public async Task<IActionResult> Index()
        {
            // ✅ VERIFICAR AUTENTICACIÓN
            var usuarioId = HttpContext.Session.GetInt32("UserId");
            if (usuarioId == null)
            {
                TempData["Error"] = "Debe iniciar sesión para ver peticiones";
                return RedirectToAction("Login", "Auth");
            }

            var rol = HttpContext.Session.GetString("Rol");
            IQueryable<PeticionServicio> query = _context.PeticionesServicio;

            // ✅ FILTRAR SEGÚN ROL
            switch (rol)
            {
                case "SOLICITANTE":
                    query = query.Where(p => p.UsuarioSolicitanteId == usuarioId);
                    break;
                case "TECNICO":
                    query = query.Where(p => p.TecnicoAsignadoId == usuarioId || p.Estado == "PENDIENTE");
                    break;
                    // COORDINADOR, SECRETARIA, PROGRAMADOR ven todo (no filter)
            }

            var peticiones = await query
            .Include(p => p.Localidad)
            .Include(p => p.UsuarioSolicitante)
            .Include(p => p.TecnicoAsignado)
            .OrderByDescending(p => p.FechaSolicitud)
            .ToListAsync();

            ViewBag.UsuarioNombre = HttpContext.Session.GetString("NombreCompleto");
            ViewBag.UsuarioRol = rol;
            ViewBag.LocalidadUsuario = HttpContext.Session.GetString("LocalidadNombre");

            return View(peticiones);
        }

        // ✅ AGREGAR: MÉTODO GET PARA MOSTRAR FORMULARIO DE CREACIÓN
        // GET: Peticiones/Crear
        public IActionResult Crear()
        {
            var usuarioId = HttpContext.Session.GetInt32("UserId");
            if (usuarioId == null)
            {
                TempData["Error"] = "Debe iniciar sesión para crear peticiones";
                return RedirectToAction("Login", "Auth");
            }

            // Crear nueva petición con datos por defecto
            var nuevaPeticion = new PeticionServicio
            {
                UsuarioSolicitanteId = usuarioId.Value,
                LocalidadId = HttpContext.Session.GetInt32("LocalidadId") ?? 1,
                FechaSolicitud = DateTime.Now,
                Estado = "PENDIENTE",
                Prioridad = "MEDIA",
                TipoServicio = "HARDWARE" // Valor por defecto
            };

            return View(nuevaPeticion);
        }

        // POST: Guardar nueva petición
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Crear(PeticionServicio peticion)
        {
            // ✅ VERIFICAR AUTENTICACIÓN
            var usuarioId = HttpContext.Session.GetInt32("UserId");
            var localidadId = HttpContext.Session.GetInt32("LocalidadId");

            if (usuarioId == null)
            {
                TempData["Error"] = "Debe iniciar sesión para crear peticiones";
                return RedirectToAction("Login", "Auth");
            }

            if (ModelState.IsValid)
            {
                // ✅ ASIGNAR DATOS AUTOMÁTICOS DE LA SESIÓN
                peticion.UsuarioSolicitanteId = usuarioId.Value;
                peticion.LocalidadId = localidadId ?? 1; // Default si no hay localidad
                peticion.FechaSolicitud = DateTime.Now;
                peticion.Estado = "PENDIENTE";

                _context.PeticionesServicio.Add(peticion);
                await _context.SaveChangesAsync();

                TempData["Success"] = "¡Petición creada exitosamente!";
                return RedirectToAction(nameof(Index));
            }

            return View(peticion);
        }

        // ✅ NUEVO: DASHBOARD PARA TÉCNICOS
        public async Task<IActionResult> Dashboard()
        {
            var usuarioId = HttpContext.Session.GetInt32("UserId");
            var rol = HttpContext.Session.GetString("Rol");

            if (usuarioId == null)
            {
                TempData["Error"] = "Debe iniciar sesión";
                return RedirectToAction("Login", "Auth");
            }

            if (rol != "TECNICO")
            {
                TempData["Error"] = "No tiene permisos para acceder al dashboard técnico";
                return RedirectToAction("Index");
            }

            var peticiones = await _context.PeticionesServicio
                .Include(p => p.Localidad)
                .Include(p => p.UsuarioSolicitante)
                .Where(p => p.Estado == "PENDIENTE" || p.Estado == "EN_PROCESO")
                .OrderByDescending(p => p.Prioridad)
                .ThenBy(p => p.FechaSolicitud)
                .ToListAsync();

            // ✅ INFORMACIÓN DEL TÉCNICO
            ViewBag.TecnicoNombre = HttpContext.Session.GetString("NombreCompleto");
            ViewBag.AreaTecnica = "Telecomunicaciones"; // Esto luego vendrá de la BD
            ViewBag.PendientesCount = peticiones.Count(p => p.Estado == "PENDIENTE");
            ViewBag.ProcesoCount = peticiones.Count(p => p.Estado == "EN_PROCESO");

            return View(peticiones);
        }

        // ✅ NUEVO: ASIGNAR PETICIÓN A TÉCNICO
        [HttpPost]
        public async Task<IActionResult> AsignarPeticion(int peticionId)
        {
            var tecnicoId = HttpContext.Session.GetInt32("UserId");
            var rol = HttpContext.Session.GetString("Rol");

            if (tecnicoId == null || rol != "TECNICO")
            {
                return Json(new { success = false, message = "No autorizado" });
            }

            try
            {
                var peticion = await _context.PeticionesServicio.FindAsync(peticionId);
                if (peticion == null)
                {
                    return Json(new { success = false, message = "Petición no encontrada" });
                }

                peticion.TecnicoAsignadoId = tecnicoId;
                peticion.Estado = "EN_PROCESO";

                _context.Update(peticion);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Petición asignada correctamente" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error: " + ex.Message });
            }
        }

        // GET: Detalles de petición
        public async Task<IActionResult> Detalles(int id)
        {
            var usuarioId = HttpContext.Session.GetInt32("UserId");
            if (usuarioId == null)
            {
                TempData["Error"] = "Debe iniciar sesión";
                return RedirectToAction("Login", "Auth");
            }

            var peticion = await _context.PeticionesServicio
                .Include(p => p.Localidad)
                .Include(p => p.UsuarioSolicitante)
                .Include(p => p.TecnicoAsignado)
                .Include(p => p.Reportes)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (peticion == null)
            {
                return NotFound();
            }

            ViewBag.UsuarioRol = HttpContext.Session.GetString("Rol");
            ViewBag.UsuarioId = usuarioId;

            return View(peticion);
        }

        // API: Obtener categorías de actividades
        [HttpGet]
        public async Task<JsonResult> ObtenerCategoriasActividades()
        {
            var categorias = await _context.CategoriasActividades
                .Where(c => c.Activo)
                .Select(c => new { id = c.Id, nombre = c.NombreCategoria })
                .ToListAsync();

            return Json(categorias);
        }

        // API: Obtener actividades por categoría
        [HttpGet]
        public async Task<JsonResult> ObtenerActividadesPorCategoria(int categoriaId)
        {
            var actividades = await _context.ActividadesDetalle
                .Where(a => a.CategoriaId == categoriaId && a.Activo)
                .Select(a => new { id = a.Id, descripcion = a.Descripcion })
                .ToListAsync();

            return Json(actividades);
        }

        // API: Obtener criterios por actividad
        [HttpGet]
        public async Task<JsonResult> ObtenerCriteriosPorActividad(int actividadId)
        {
            // Obtener código de actividad para filtrar criterios
            var actividad = await _context.ActividadesDetalle
                .Where(a => a.Id == actividadId)
                .Select(a => a.CodigoActividad)
                .FirstOrDefaultAsync();

            if (actividad != null && actividad.Length > 0)
            {
                var primerCaracter = actividad.Substring(0, 1);
                var criterios = await _context.CriteriosReparacion
                    .Where(c => c.Codigo.StartsWith(primerCaracter) && c.Activo)
                    .Select(c => new { id = c.Id, descripcion = c.Descripcion })
                    .ToListAsync();

                return Json(criterios);
            }

            return Json(new List<object>());
        }

        // API: Obtener todas las localidades
        [HttpGet]
        public async Task<JsonResult> ObtenerTodasLocalidades()
        {
            var localidades = await _context.Localidades
                .Where(l => l.Activo)
                .Select(l => new { id = l.Id, nombre = l.Nombre })
                .OrderBy(l => l.nombre)
                .ToListAsync();

            return Json(localidades);
        }

        // GET: Editar petición
        public async Task<IActionResult> Editar(int id)
        {
            var usuarioId = HttpContext.Session.GetInt32("UserId");
            if (usuarioId == null)
            {
                return RedirectToAction("Login", "Auth");
            }

            var peticion = await _context.PeticionesServicio
                .Include(p => p.Localidad)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (peticion == null)
            {
                return NotFound();
            }

            return View(peticion);
        }

        // POST: Actualizar petición
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Editar(int id, PeticionServicio peticion)
        {
            if (id != peticion.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(peticion);
                    await _context.SaveChangesAsync();

                    TempData["Success"] = "¡Petición actualizada exitosamente!";
                    return RedirectToAction(nameof(Index));
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!PeticionExists(peticion.Id))
                    {
                        return NotFound();
                    }
                    else
                    {
                        throw;
                    }
                }
            }
            return View(peticion);
        }

        // POST: Eliminar petición
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Eliminar(int id)
        {
            var usuarioId = HttpContext.Session.GetInt32("UserId");
            if (usuarioId == null)
            {
                return RedirectToAction("Login", "Auth");
            }

            var peticion = await _context.PeticionesServicio.FindAsync(id);
            if (peticion == null)
            {
                return NotFound();
            }

            _context.PeticionesServicio.Remove(peticion);
            await _context.SaveChangesAsync();

            TempData["Success"] = "¡Petición eliminada exitosamente!";
            return RedirectToAction(nameof(Index));
        }

        private bool PeticionExists(int id)
        {
            return _context.PeticionesServicio.Any(e => e.Id == id);
        }
    }
}