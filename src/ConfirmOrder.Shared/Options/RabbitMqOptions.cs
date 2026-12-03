namespace ConfirmOrder.Shared.Options;

public class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    /// <summary>
    /// When false, MassTransit runs with InMemory transport so you can test without RabbitMQ installed.
    /// Set to true when RabbitMQ is running.
    /// </summary>
    public bool Enabled { get; set; } = false;
    public string Host { get; set; } = "localhost";
    public string VirtualHost { get; set; } = "/";
    public string Username { get; set; } = "guest";
    public string Password { get; set; } = "guest";
}
