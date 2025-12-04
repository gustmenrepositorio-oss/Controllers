using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaReportesWeb.Data;
using SistemaReportesWeb.Models;
using System.Security.Cryptography;
using System.Text;

namespace SistemaReportesWeb.Controllers
{
    public class AuthController : Controller
    {
        private readonly ApplicationDbContext _context;

        // ✅ OPTIMIZADO: Constructor primary
        public AuthController(ApplicationDbContext context) => _context = context;

        // GET: Login
        public IActionResult Login()
        {
            // ✅ POLICÍA 1: Verificar sesión actual
            Console.WriteLine("👮 === POLICÍA SESIÓN ===");
            Console.WriteLine($"UserID en sesión: {HttpContext.Session.GetInt32("UserId")}");
            Console.WriteLine($"Rol en sesión: {HttpContext.Session.GetString("Rol")}");

            if (HttpContext.Session.GetInt32("UserId") != null)
            {
                var rol = HttpContext.Session.GetString("Rol") ?? "SOLICITANTE";
                Console.WriteLine($"🎯 Ya autenticado - Redirigiendo a: {(rol == "TECNICO" ? "Dashboard" : "Peticiones")}");
                return rol == "TECNICO"
                    ? RedirectToAction("Dashboard", "Peticiones")
                    : RedirectToAction("Index", "Peticiones");
            }

            Console.WriteLine("🔐 No hay sesión - Mostrando formulario de login");
            return View();
        }

        // POST: Login
        [HttpPost]
        public async Task<IActionResult> Login(string username, string password)
        {
            try
            {
                // ✅ POLICÍA 2: Inicio del proceso
                Console.WriteLine($"👮 === POLICÍA LOGIN INICIADO ===");
                Console.WriteLine($"📧 Usuario recibido: '{username}'");
                Console.WriteLine($"🔑 Contraseña recibida: '{password}' (longitud: {password?.Length})");

                // ✅ VALIDAR PARÁMETROS
                if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
                {
                    Console.WriteLine("❌ Usuario o contraseña vacíos");
                    TempData["Error"] = "Usuario y contraseña son requeridos";
                    return View();
                }

                // ✅ POLICÍA 3: Buscar usuario en BD - SIN INCLUDE
                Console.WriteLine("🔍 Buscando usuario en base de datos...");

                // ✅ CORREGIDO: Sin Include para evitar errores de relaciones
                var usuario = await _context.Usuarios
                    .FirstOrDefaultAsync(u => u.Username == username && u.Activo);

                Console.WriteLine($"👤 Usuario encontrado: {(usuario != null ? "SÍ" : "NO")}");
                if (usuario != null)
                {
                    Console.WriteLine($"   📝 Username: {usuario.Username}");
                    Console.WriteLine($"   🔑 Password (BD): {usuario.Password}");
                    Console.WriteLine($"   🔑 PasswordHash (BD): {usuario.PasswordHash}");
                    Console.WriteLine($"   🎭 Rol: {usuario.Rol}");
                    Console.WriteLine($"   ✅ Activo: {usuario.Activo}");
                }

                // ✅ POLICÍA 4: Verificación de credenciales
                bool loginExitoso = false;
                string tipoVerificacion = "NINGUNA";

                if (usuario != null)
                {
                    // ✅ VERIFICAR AMBOS CAMPOS DE CONTRASEÑA
                    bool esHashValido = VerifyPassword(password, usuario.PasswordHash ?? "") ||
                                       VerifyPassword(password, usuario.Password ?? "");

                    // Caso 2: Verificar contraseña en TEXTO PLANO
                    bool esTextoPlanoValido = (usuario.Password ?? "") == password ||
                                             (usuario.PasswordHash ?? "") == password;

                    // Caso 3: Verificar hash SHA256 en formato hexadecimal
                    bool esHexValido = VerifySha256Hex(password, usuario.Password ?? "") ||
                                      VerifySha256Hex(password, usuario.PasswordHash ?? "");

                    loginExitoso = esHashValido || esTextoPlanoValido || esHexValido;

                    // ✅ POLICÍA 5: Reporte de verificación
                    Console.WriteLine("🔐 === VERIFICACIÓN DE CREDENCIALES ===");
                    Console.WriteLine($"✅ Hash válido: {esHashValido}");
                    Console.WriteLine($"✅ Texto plano válido: {esTextoPlanoValido}");
                    Console.WriteLine($"✅ Hex válido: {esHexValido}");
                    Console.WriteLine($"🎯 Login exitoso: {loginExitoso}");

                    if (esHashValido) tipoVerificacion = "HASH";
                    else if (esTextoPlanoValido) tipoVerificacion = "TEXTO_PLANO";
                    else if (esHexValido) tipoVerificacion = "HEX";
                }

                if (loginExitoso && usuario != null)
                {
                    // ✅ POLICÍA 6: Creación de sesión
                    Console.WriteLine("💾 === CREANDO SESIÓN ===");

                    HttpContext.Session.SetInt32("UserId", usuario.Id);
                    HttpContext.Session.SetString("Username", usuario.Username ?? "");
                    HttpContext.Session.SetString("NombreCompleto", usuario.NombreCompleto ?? "");
                    HttpContext.Session.SetString("Rol", usuario.Rol ?? "SOLICITANTE");
                    HttpContext.Session.SetInt32("LocalidadId", usuario.LocalidadId ?? 0);

                    // ✅ CORREGIDO: Sin acceso a Localidad.Nombre (porque quitamos el Include)
                    HttpContext.Session.SetString("LocalidadNombre", usuario.Region ?? "Desconocida");

                    Console.WriteLine($"✅ Sesión creada - UserId: {usuario.Id}, Rol: {usuario.Rol}");
                    Console.WriteLine($"🎯 Tipo de verificación: {tipoVerificacion}");

                    TempData["Success"] = $"¡Bienvenido {usuario.NombreCompleto}!";

                    // ✅ POLICÍA 7: Redirección
                    var rolRedireccion = usuario.Rol ?? "SOLICITANTE";
                    Console.WriteLine($"🔄 Redirigiendo según rol: {(rolRedireccion == "TECNICO" ? "Dashboard" : "Peticiones/Index")}");

                    return rolRedireccion == "TECNICO"
                        ? RedirectToAction("Dashboard", "Peticiones")
                        : RedirectToAction("Index", "Peticiones");
                }

                // ✅ POLICÍA 8: Fallo de login
                Console.WriteLine("❌ === LOGIN FALLIDO ===");
                Console.WriteLine($"🚫 Razón: {(usuario == null ? "Usuario no encontrado" : "Credenciales inválidas")}");

                TempData["Error"] = "Usuario o contraseña incorrectos";
                return View();
            }
            catch (Exception ex)
            {
                // ✅ POLICÍA 9: Manejo de errores
                Console.WriteLine($"💥 === ERROR CRÍTICO ===");
                Console.WriteLine($"💥 Mensaje: {ex.Message}");
                Console.WriteLine($"💥 StackTrace: {ex.StackTrace}");
                if (ex.InnerException != null)
                {
                    Console.WriteLine($"💥 InnerException: {ex.InnerException.Message}");
                }

                TempData["Error"] = "Error en el sistema. Verifique la consola para detalles.";
                return View();
            }
        }

        // Logout
        public IActionResult Logout()
        {
            Console.WriteLine("👮 === POLICÍA LOGOUT ===");
            Console.WriteLine($"🔓 Cerrando sesión del usuario: {HttpContext.Session.GetString("Username")}");

            HttpContext.Session.Clear();
            TempData["Success"] = "Sesión cerrada correctamente";

            Console.WriteLine("✅ Sesión limpiada - Redirigiendo a Login");
            return RedirectToAction("Login");
        }

        // ✅ OPTIMIZADO: Métodos estáticos
        private static string HashPassword(string password)
        {
            var bytes = Encoding.UTF8.GetBytes(password ?? "");
            var hash = SHA256.HashData(bytes);
            return Convert.ToBase64String(hash);
        }

        private static bool VerifyPassword(string password, string storedHash)
        {
            if (string.IsNullOrEmpty(storedHash))
            {
                Console.WriteLine($"   🚫 storedHash está vacío o nulo");
                return false;
            }

            var hash = HashPassword(password ?? "");
            bool resultado = hash == storedHash;
            Console.WriteLine($"   🔍 VerifyPassword: '{password}' vs storedHash - Resultado: {resultado}");
            return resultado;
        }

        // ✅ OPTIMIZADO: Verificación hexadecimal
        private static bool VerifySha256Hex(string password, string storedHash)
        {
            if (string.IsNullOrEmpty(storedHash))
            {
                Console.WriteLine($"   🚫 storedHash (hex) está vacío o nulo");
                return false;
            }

            var bytes = Encoding.UTF8.GetBytes(password ?? "");
            var hash = SHA256.HashData(bytes);
            var hexHash = Convert.ToHexString(hash).ToLower();

            bool resultado = string.Equals(hexHash, storedHash, StringComparison.OrdinalIgnoreCase);
            Console.WriteLine($"   🔍 VerifySha256Hex: '{password}' vs '{storedHash}' - Resultado: {resultado}");
            return resultado;
        }
    }
}