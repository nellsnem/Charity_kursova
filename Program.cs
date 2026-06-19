var builder = WebApplication.CreateBuilder(args);

// 1. Додаємо політику CORS (залишили один чистий блок)
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// Add services to the container.
builder.Services.AddControllers();

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// 2. Налаштування конвеєра запитів (HTTP pipeline)
app.UseStaticFiles(); // Дозволяє роздавати HTML сторінки з папки wwwroot

app.UseCors("AllowAll"); // Увімкнення CORS (залишили один раз)

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();