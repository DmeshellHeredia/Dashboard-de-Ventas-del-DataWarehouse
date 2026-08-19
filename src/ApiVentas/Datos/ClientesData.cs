namespace ApiVentas.Datos;

// IDs empiezan en 90001 para no colisionar con los IDs del CSV principal (~1-5000)
public record ClienteRespuesta(
    int    ClienteId,
    string Nombre,
    string Apellido,
    string Correo,
    string Telefono,
    string Ciudad,
    string Pais);

public static class ClientesData
{
    public static List<ClienteRespuesta> Obtener() => new()
    {
        new(90001, "Valeria",   "Morales",    "valeria.morales@ejemplo.mx",    "+52 81 1234 5678", "Monterrey",        "México"),
        new(90002, "Santiago",  "Reyes",      "santiago.reyes@ejemplo.cl",     "+56 9 8765 4321",  "Santiago",         "Chile"),
        new(90003, "Camila",    "Vargas",     "camila.vargas@ejemplo.co",      "+57 321 456 7890", "Medellín",         "Colombia"),
        new(90004, "Mateo",     "Fernández",  "mateo.fernandez@ejemplo.ar",    "+54 11 5678 9012", "Córdoba",          "Argentina"),
        new(90005, "Lucía",     "Castillo",   "lucia.castillo@ejemplo.pe",     "+51 1 234 5678",   "Lima",             "Perú"),
        new(90006, "Andrés",    "Jiménez",    "andres.jimenez@ejemplo.ec",     "+593 99 876 5432", "Guayaquil",        "Ecuador"),
        new(90007, "Valentina", "Romero",     "valentina.romero@ejemplo.uy",   "+598 9 123 4567",  "Montevideo",       "Uruguay"),
        new(90008, "Felipe",    "Torres",     "felipe.torres@ejemplo.ve",      "+58 212 345 6789", "Caracas",          "Venezuela"),
        new(90009, "Isabela",   "Núñez",      "isabela.nunez@ejemplo.py",      "+595 981 234 567", "Asunción",         "Paraguay"),
        new(90010, "Javier",    "Herrera",    "javier.herrera@ejemplo.bo",     "+591 7 654 3210",  "Santa Cruz",       "Bolivia"),
        new(90011, "Daniela",   "Mendoza",    "daniela.mendoza@ejemplo.cr",    "+506 8765 4321",   "San José",         "Costa Rica"),
        new(90012, "Ricardo",   "Soto",       "ricardo.soto@ejemplo.gt",       "+502 5678 9012",   "Ciudad de Guatemala", "Guatemala"),
        new(90013, "Sofía",     "Pereira",    "sofia.pereira@ejemplo.br",      "+55 11 9876 5432", "São Paulo",        "Brasil"),
        new(90014, "Carlos",    "Gutiérrez",  "carlos.gutierrez@ejemplo.mx",   "+52 33 8765 4321", "Guadalajara",      "México"),
        new(90015, "María",     "Delgado",    "maria.delgado@ejemplo.es",      "+34 612 345 678",  "Barcelona",        "España"),
    };
}
