using Google.Cloud.Diagnostics.AspNetCore;
using iot.Repository;
using iot.Services;
using iot.Services.Workflow;
using IotAPI.Middleware;
using ker.Hubs;
using Microsoft.AspNetCore.Authentication;
using ker.Models;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Newtonsoft.Json;
using System;

namespace IotAPI
{


    public class Startup
    {
        readonly string MyAllowSpecificOrigins = "_myAllowSpecificOrigins";

        public Startup(IConfiguration configuration)
        {
            Configuration = configuration;
        }

        public IConfiguration Configuration { get; }

        // This method gets called by the runtime. Use this method to add services to the container.
        public void ConfigureServices(IServiceCollection services)
        {            
            services.Configure<CookiePolicyOptions>(options =>
            {
                options.CheckConsentNeeded = context => false;
                options.MinimumSameSitePolicy = SameSiteMode.None;
            });

            services.ConfigureNonBreakingSameSiteCookies();

            services.AddCors(options =>
            {
                options.AddPolicy(name: MyAllowSpecificOrigins,
                                  builder =>
                                  {
                                      builder.WithOrigins(
                                          "http://hrdlicky.eu"
                                          ,"http://www.hrdlicky.eu"
                                          , "http://localhost:53771"
                                          //                                          ,"http://hrdlicky.aspifyhost.com"
                                          )
                                      .SetIsOriginAllowed((host) => true)
                                      .AllowAnyHeader()
                                      .AllowCredentials()
                                      .AllowAnyMethod();
                                  });
            });

            services.AddSignalR();

            services.AddMemoryCache();
            services.AddHttpClient<BragerService>();
            services.AddHttpClient("TuyaHttp");
            services.AddHttpClient("SolaxHttp");
            services.AddScoped<SolaxService>();
            services.AddScoped<SolaxSamplerService>();
            services.AddScoped<IotSampleService>();
            services.AddScoped<Iiot_deviceRepository, iot_deviceRepository>();
            services.AddScoped<Iiot_sampleRepository, iot_sampleRepository>();
            services.AddScoped<Iiot_taskRepository, iot_taskRepository>();
            services.AddScoped<Iiot_workflowRepository, iot_workflowRepository>();
            services.AddScoped<Iiot_workflowRunRepository, iot_workflowRunRepository>();
            services.AddScoped<Iiot_workflowStateRepository, iot_workflowStateRepository>();
            services.AddScoped<WorkflowService>();
            services.AddHostedService<WorkflowWorker>();
            services.AddDbContext<DBContext>(options =>
             options.UseSqlServer(Configuration.GetConnectionString("DefaultConnection")));


            //services.AddDefaultIdentity<IdentityUser>(
            //    options => options.SignIn.RequireConfirmedAccount = true)
            //    //                .AddRoles<IdentityRole>()
            //    .AddEntityFrameworkStores<KerContext>();


            services.AddControllers()    
                .AddNewtonsoftJson(x =>
                {
                    x.SerializerSettings.ReferenceLoopHandling = ReferenceLoopHandling.Ignore;
                    x.SerializerSettings.DateTimeZoneHandling = Newtonsoft.Json.DateTimeZoneHandling.Utc;
                });

            var authenticationBuilder = services.AddAuthentication(options =>
            {
                options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            })
                .AddCookie(options =>
                {
                    //If you're using Chrome against localhost, you may have run into a change in Chrome cookie-handling behaviour.
                    //To verify, navigate to chrome://flags/ and change "Cookies without SameSite must be secure" to "Disabled".

                    options.LoginPath = "/account/google-login";
                    options.SlidingExpiration = true;
                    options.ExpireTimeSpan = TimeSpan.FromDays(30);
                    options.Events = new Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationEvents
                    {
                        OnRedirectToLogin = ctx =>
                        {
                            // Return 401 for API requests instead of redirecting to Google login
                            if (ctx.Request.Path.StartsWithSegments("/api"))
                            {
                                ctx.Response.StatusCode = 401;
                                return System.Threading.Tasks.Task.CompletedTask;
                            }
                            ctx.Response.Redirect(ctx.RedirectUri);
                            return System.Threading.Tasks.Task.CompletedTask;
                        }
                    };
                });

            IConfigurationSection googleAuthNSection = Configuration.GetSection("Google");
            var googleClientId = googleAuthNSection["ClientId"];
            var googleClientSecret = googleAuthNSection["ClientSecret"];
            if (!string.IsNullOrWhiteSpace(googleClientId) && !string.IsNullOrWhiteSpace(googleClientSecret))
            {
                authenticationBuilder.AddGoogle(options =>
                {
                    options.ClientId = googleClientId;
                    options.ClientSecret = googleClientSecret;
                });
            }

            services.Configure<CookiePolicyOptions>(options =>
            {
                // This lambda determines whether user consent for non-essential cookies is needed for a given request.
                options.CheckConsentNeeded = context => false;
                options.MinimumSameSitePolicy = SameSiteMode.None;
            });

            services.AddScoped<IClaimsTransformation, UserRoleClaimsTransformation>();
            services.AddAuthorization();
        }


        // This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
            }

            app.UseRouting();

            app.UseCors(MyAllowSpecificOrigins);

            app.UseCookiePolicy();
            app.UseAuthentication();
            app.UseAuthorization();

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllers();
                endpoints.MapHub<ServerUpdateHub>("/serverupdatehub");
            });
        }
    }
}