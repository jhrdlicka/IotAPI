using System;
using System.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.EntityFrameworkCore;
using ker.Models;
using Microsoft.AspNetCore.Http;
using Google.Cloud.Diagnostics.AspNetCore;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Newtonsoft.Json;
using ker.Hubs;
using iot.Repository;
using iot.Services;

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
            services.AddSingleton<TuyaSignatureService>();
            services.AddSingleton<TuyaTokenService>(sp =>
                new TuyaTokenService(
                    sp.GetRequiredService<System.Net.Http.IHttpClientFactory>().CreateClient("TuyaHttp"),
                    Configuration,
                    sp.GetRequiredService<TuyaSignatureService>()));
            services.AddTransient<TuyaApiClient>(sp =>
                new TuyaApiClient(
                    sp.GetRequiredService<System.Net.Http.IHttpClientFactory>().CreateClient("TuyaHttp"),
                    sp.GetRequiredService<TuyaSignatureService>(),
                    sp.GetRequiredService<TuyaTokenService>()));
            services.AddScoped<TuyaDeviceService>();
            services.AddScoped<TuyaSamplerService>();

            services.AddDbContext<DBContext>(options =>
             options.UseSqlServer(Configuration.GetConnectionString("DefaultConnection")));

            //  services.AddDbContext<KerContext>(opt =>
            //   opt.UseInMemoryDatabase("Ker"));

            //services.AddDefaultIdentity<IdentityUser>(
            //    options => options.SignIn.RequireConfirmedAccount = true)
            //    //                .AddRoles<IdentityRole>()
            //    .AddEntityFrameworkStores<KerContext>();


            services.AddControllers()    
                .AddNewtonsoftJson(x =>
                {
                    x.SerializerSettings.ReferenceLoopHandling = ReferenceLoopHandling.Ignore;
                });

            var authenticationBuilder = services.AddAuthentication(options =>
            {
                options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            })
                .AddCookie(options =>
                {
                    //If you're using Chrome against localhost, you may have run into a change in Chrome cookie-handling behaviour.
                    //To verify, navigate to chrome://flags/ and change "Cookies without SameSite must be secure" to "Disabled".

                    options.LoginPath = "/account/google-login"; // Must be lowercase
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

            services.AddAuthorization(options =>
            {
                options.AddPolicy("AllowedUsersOnly", policy =>
                {
                    policy.RequireAssertion(context =>
                    {
                        //Here you can get many resouces from context, i get a claim here for example
                        var name = context.User.Claims.FirstOrDefault(x => x.Type == ClaimTypes.Name)?.Value;

                        //write your logic to check user name .
                        var email = context.User.Claims.FirstOrDefault(x => x.Type == ClaimTypes.Email)?.Value;

                        if (email == "hrdlicka.jan@gmail.com")
                            return true;
                        if (email == "bhrdlickova@gmail.com")
                            return true;

                        return false;
                    });
                });

                options.AddPolicy("PCMUsersOnly", policy =>
                {
                    policy.RequireAssertion(context =>
                    {
                        //write your logic to check user name .
                        var email = context.User.Claims.FirstOrDefault(x => x.Type == ClaimTypes.Email)?.Value;

                        if (email == "hrdlicka.jan@gmail.com")
                            return true;
                        if (email == "mgr.barborahrdlickova@gmail.com")
                            return true;

                        return false;
                    });
                }); 
            });
        }



        // This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
            }

//            app.UseHttpsRedirection();

            app.UseRouting();

            app.UseCors(MyAllowSpecificOrigins);

            app.UseCookiePolicy();
            app.UseAuthentication();
            app.UseAuthorization();

            /*
            app.UseCors(builder =>
            {
                builder.WithOrigins("http://hrdlicky.eu"
                                          , "http://www.hrdlicky.eu"
                                          , "http://localhost:53771"
                                          , "https://localhost:53771")
                    .AllowAnyHeader()
                    .WithMethods("GET", "POST")
                    .AllowCredentials();
            });
            */

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllers();
                endpoints.MapHub<ServerUpdateHub>("/serverupdatehub");
                //                endpoints.MapHub<ServerUpdateHub>("/serverupdatehub").RequireCors(MyAllowSpecificOrigins);
            });
        }
    }
}