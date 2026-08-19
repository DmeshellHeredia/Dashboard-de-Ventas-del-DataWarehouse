namespace ApiVentas.Datos;

// IDs empiezan en 90001 para no colisionar con los IDs del CSV principal (~1-2000)
public record ProductoRespuesta(
    int     ProductoId,
    string  NombreProducto,
    string  Categoria,
    decimal Precio,
    int     Existencias);

public static class ProductosData
{
    public static List<ProductoRespuesta> Obtener() => new()
    {
        new(90001, "Auriculares Inalámbricos Pro",     "Electronics",  129.99m,  85),
        new(90002, "Mochila Ergonómica 40L",           "Sports",        79.99m, 120),
        new(90003, "Cafetera de Cápsulas Premium",     "Home",          89.99m,  60),
        new(90004, "Camiseta Deportiva Térmica",       "Clothing",      34.99m, 200),
        new(90005, "Rompecabezas 1000 Piezas",         "Toys",          24.99m, 150),
        new(90006, "Libro: Diseño de Bases de Datos",  "Books",         49.99m,  40),
        new(90007, "Proteína en Polvo Sabor Vainilla", "Food",          59.99m,  90),
        new(90008, "Teclado Mecánico RGB",             "Electronics",   99.99m,  55),
        new(90009, "Silla de Oficina Lumbar",          "Home",         249.99m,  30),
        new(90010, "Zapatillas Running Ultralight",    "Sports",       119.99m,  75),
    };
}
