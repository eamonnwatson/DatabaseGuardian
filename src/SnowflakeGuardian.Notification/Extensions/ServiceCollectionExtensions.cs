using System.Net;
using System.Net.Mail;
using FluentEmail.Core;
using FluentEmail.Smtp;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SnowflakeGuardian.Core.Interfaces;
using SnowflakeGuardian.Notification.Options;

namespace SnowflakeGuardian.Notification.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSnowflakeGuardianNotification(this IServiceCollection services, Action<NotificationOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var notificationOptions = new NotificationOptions();
        configure(notificationOptions);

        services.Configure(configure);
        RegisterFluentEmail(services, notificationOptions);
        services.AddTransient<INotificationService, EmailNotificationService>();

        return services;
    }

    public static IServiceCollection AddSnowflakeGuardianNotification(this IServiceCollection services, IConfigurationSection section)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(section);

        var notificationOptions = section.Get<NotificationOptions>() ?? new NotificationOptions();

        services.Configure<NotificationOptions>(section);
        RegisterFluentEmail(services, notificationOptions);
        services.AddTransient<INotificationService, EmailNotificationService>();

        return services;
    }

    private static void RegisterFluentEmail(IServiceCollection services, NotificationOptions options)
    {
        services
            .AddFluentEmail(options.FromAddress, options.FromDisplayName)
            .AddSmtpSender(() => CreateSmtpClient(options));
    }

    private static SmtpClient CreateSmtpClient(NotificationOptions options)
    {
        var smtpClient = new SmtpClient(options.SmtpHost, options.SmtpPort)
        {
            EnableSsl = options.EnableSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = false
        };

        if (!string.IsNullOrWhiteSpace(options.SmtpUsername))
            smtpClient.Credentials = new NetworkCredential(options.SmtpUsername, options.SmtpPassword);

        return smtpClient;
    }
}
