using JobHunting.Domain.Repositories;
using JobHunting.Infrastructure.Persistence;
using JobHunting.Infrastructure.Persistence.Repositories;
using JobHunting.Application.Services.Interface;
using JobHunting.Infrastructure.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Text;


namespace JobHunting.Infrastructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructure(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            services.AddDbContext<AppDbContext>(options =>
            {
                options.UseSqlServer(  
                    configuration.GetConnectionString("DefaultConnection"),
                    b => b.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName));
            });

            services.AddScoped<IJobApplicationRepository, JobApplicationRepository>();
            services.AddScoped<IJobPostingRepository, JobPostingRepository>();
            services.AddScoped<ICalendarRepository, CalendarRepository>();
            services.AddScoped<ICompanyRepository, CompanyRepository>();
            services.AddScoped<IUnitOfWork, EfUnitOfWork>();
            services.AddScoped<IUserRepository, UserRepository>();
            services.AddScoped<IRefreshSessionStore, RefreshSessionStore>();
            services.AddScoped<IDocumentRepository, DocumentRepository>();
            services.AddSingleton<IResumeFileStore>(_ => new LocalResumeFileStore(
                configuration["ResumeStorage:RootPath"] ?? Path.Combine(AppContext.BaseDirectory, "App_Data", "resumes")));
            services.AddScoped(typeof(IRepository<,>), typeof(BaseRepository<,>));

            return services;
        }
    }
}
