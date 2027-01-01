using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Nova.Core.Astronomy;
using Nova.Core.Equipment;
using Nova.Core.Focusing;
using Nova.Core.Guiding;
using Nova.Core.Imaging;
using Nova.Server.Services;

namespace Nova.Server.Api;

/// <summary>Kind is "Camera" or "Mount"; a null name means automatic (first found).</summary>
public sealed record SelectDeviceRequest(DeviceKind Kind, string? Name);
/// <summary>Saves what's in use now as an equipment profile (OriginalName: the profile to replace or rename).</summary>
public sealed record EquipmentProfileRequest(string Name, string? OriginalName = null);

/// <summary>Element name to new value, e.g. { "values": { "PORT": "/dev/ttyACM0" } }.</summary>
public sealed record SetPropertyRequest(Dictionary<string, string> Values);
public sealed record RestoreSettingRequest(string Property, bool Restore);

/// <summary>
/// Saves an optics preset for a camera (millimetres) and makes it active. Set <c>OriginalName</c> to rename one.
/// </summary>
public sealed record OpticsRequest(string Camera, string Name, double FocalLength, double Aperture, string? OriginalName = null);
public sealed record NicknameRequest(string Device, string? Nickname);
public sealed record ClockFormatRequest(string? Clock);
public sealed record SunAvoidanceRequest(double? Degrees = null, bool? Enabled = null);

/// <summary>Seconds the mount is left to settle after every GoTo (0 for none).</summary>
public sealed record SettleRequest(double Seconds);

/// <summary>The Image tab's Live stack switch: stack Expose and Loop frames.</summary>
public sealed record LiveStackRequest(bool Enabled);
public sealed record LiveStackKeyRequest(string? Key = null);
public sealed record DeleteFileRequest(string? Root, string? Path, string? Password);

public sealed record OpticsPresetRequest(string Camera, string Name);

/// <summary>Save frames to "local" (the mini PC) or "usb"; Device picks which drive when there's more than one.</summary>
public sealed record StorageTargetRequest(string Target, string? Device = null);

/// <summary>A FITS file in the image folders to open: Root "local" or "usb", Path relative to it.</summary>
public sealed record OpenFileRequest(string Root, string Path);

/// <summary>A night's folder (yyyy-MM-dd) on the mini PC to copy to the USB drive.</summary>
public sealed record StorageCopyRequest(string Night);

/// <summary>The gain and offset a camera is given whenever it connects; both null to leave the driver's own.</summary>
public sealed record CameraDefaultsRequest(string Camera, double? Gain, double? Offset);
/// <summary>A camera to add (by its driver's name) or forget.</summary>
public sealed record CameraNameRequest(string Camera);
/// <summary>The sensor of a camera that isn't connected: pixels across and down, pixel size in µm.</summary>
public sealed record CameraSensorRequest(string Camera, int Width, int Height, double PixelSize);
/// <summary>A filter wheel's names by slot (index 0 = slot 1).</summary>
public sealed record FilterNamesRequest(string Wheel, List<string> Names);
public sealed record FilterWheelRequest(string Wheel);

/// <summary>Bluetooth on for one mount (by name and/or address; one is required) or off (USB).</summary>
public sealed record MountBluetoothRequest(bool Enabled, string? Mount = null, string? Address = null);

/// <summary>Latitude +N, longitude +E (-180..180), elevation in metres. Set OriginalName to rename.</summary>
public sealed record SiteRequest(string Name, double Latitude, double Longitude, double Elevation, string? OriginalName = null);

public sealed record SiteNameRequest(string Name);
public sealed record HorizonRequest(string Name, List<HorizonPoint> Points, double Margin, List<HorizonLabel>? Labels = null);
public sealed record HorizonFileRequest(string Text);

public sealed record FocuserMoveRequest(int Position);

/// <summary>1-based slot, as on the wheel.</summary>
public sealed record FilterWheelMoveRequest(int Slot);

public sealed record RotatorMoveRequest(double Angle);

/// <param name="Brightness">Null keeps the panel's brightness.</param>
public sealed record FlatPanelLightRequest(bool On, double? Brightness = null);

public sealed record FlatPanelCoverRequest(bool Closed);
public sealed record PowerOutputRequest(string Id, bool On);
public sealed record DewHeaterRequest(string Id, bool? On = null, double? Level = null, bool? Auto = null);
public sealed record PowerKeepRequest(string Id, bool Keep);

/// <summary>Settle: within <c>SettlePixels</c> for <c>SettleSeconds</c>, giving up after <c>SettleTimeout</c>.</summary>
public sealed record GuideRequest(bool Recalibrate = false, double SettlePixels = 1.5, double SettleSeconds = 10, double SettleTimeout = 60);

public sealed record GuiderProfileRequest(int Id);

/// <summary>"phd2" or "nova".</summary>
public sealed record GuiderBackendRequest(string Backend);

/// <summary>Dark exposures (seconds) for the guide camera, and how many darks to take at each.</summary>
public sealed record GuideDarksRequest(double[] Exposures, int Frames = 5);

/// <summary>A running sequence's new refocus triggers and end-of-night steps.</summary>
public sealed record SequenceLiveRequest(SequenceAutofocus Autofocus, SequenceEnd End);

/// <summary>One of the webcam's controls (its V4L2 name) and the value to set.</summary>
public sealed record WebcamControlRequest(string Name, int Value);

/// <summary>A guide settings profile, by name.</summary>
public sealed record GuideProfileRequest(string Name);

/// <summary>How long the guiding assistant follows the star unguided.</summary>
public sealed record GuidingAssistantRequest(double Seconds = 120);

/// <summary>A point of the guide frame, in its pixels.</summary>
public sealed record GuideStarRequest(double X, double Y);

public sealed record GuiderEquipmentRequest(bool Connected);

public sealed record DitherRequest(double Pixels = 5, bool RaOnly = false, double SettlePixels = 1.5, double SettleSeconds = 10, double SettleTimeout = 60);

/// <summary>Signed steps: negative moves in, positive moves out.</summary>
public sealed record FocuserStepRequest(int Steps);

/// <summary>
/// Saves a named focuser position; without <c>Position</c>, wherever the focuser is now (read on the server,
/// so it's exact even right after a move). Set <c>OriginalName</c> to rename one.
/// </summary>
public sealed record FocusPresetRequest(string Focuser, string Name, int? Position = null, string? OriginalName = null);
public sealed record FocusPresetDeleteRequest(string Focuser, string Name);

public sealed record SequenceNameRequest(string Name);

/// <summary>The text of a plan file picked on this computer.</summary>
public sealed record PlanFileRequest(string? Text);

/// <summary>Restart or shut down the mini PC; optionally park the mount and turn the cooler off first.</summary>
public sealed record PowerRequest(bool Park = true, bool CoolerOff = true);
public sealed record ClockRequest(DateTimeOffset Utc);
public sealed record UpdateSettingsRequest(bool Enabled);
public sealed record UpdateInstallRequest(string? Version);
public sealed record SequenceCountRequest(int Row, int Count, int Target = 0);

/// <summary>
/// Manual motion: <c>Move</c> true starts or keeps moving (repeat it while the button is held; it stops by itself
/// about a second after the last one), false stops that axis. No direction with false stops everything.
/// </summary>
public sealed record MotionRequest(MotionDirection? Direction, bool Move);
public sealed record SlewRateRequest(string Name);

/// <summary>Simulator only: turn the virtual polar alignment knobs by this many arcminutes.</summary>
public sealed record KnobRequest(double Altitude, double Azimuth);

/// <summary>The simulated weather station's verdict: Safe, Warning or Unsafe.</summary>
public sealed record SimulatedWeatherRequest(WeatherSafety Safety);

public sealed record ExposeRequest(double Duration, bool Save = true);

/// <summary>J2000 RA in hours and Dec in degrees, as decimal ("5.588") or sexagesimal ("05:35:17", "-05 23 28").</summary>
public sealed record SlewRequest(string Ra, string Dec);

public sealed record HistorySizeRequest(int Size);

public sealed record DriversRequest(List<string> Drivers);
public sealed record SetupHiddenRequest(bool Hidden);
public sealed record MeasureOffsetsRequest(int? Passes);
public sealed record FocusOffsetsRequest(string Focuser, bool Enabled, string? Reference, Dictionary<string, int> Offsets);
public sealed record NotificationsRequest(NotificationSettings Settings, string? Token);
public sealed record PasswordRequest(string? Password);
public sealed record ChangePasswordRequest(string? Current, string? New);

public sealed record PinRequest(bool Pinned);

/// <param name="Angle">Position angle of the frame's top, degrees.</param>
public sealed record RotationMatchRequest(string Ra, string Dec, double Angle);

public static class NovaApi
{
    public static void MapNovaApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/status", (StatusReporter status) => status.GetSnapshot());
        api.MapGet("/log", (ActivityLog log) => log.Recent);
        // The mini PC's CPU, memory, temperature and disks (the Mini PC tab asks every few seconds while it's open).
        api.MapGet("/system/stats", (SystemStatsService stats, CancellationToken ct) => stats.ReadAsync(ct));

        // Webcam view: the rig, from indoors. Captures only while a browser watches the stream.
        api.MapGet("/webcam", (WebcamService webcam) => webcam.Status);
        api.MapPost("/webcam/settings", (WebcamSettings settings, WebcamService webcam) =>
        {
            try
            {
                webcam.UpdateSettings(settings);
                return Results.NoContent();
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });
        // The webcam's own controls (v4l2-ctl): brightness, exposure, white balance… Set ones are kept per webcam.
        api.MapGet("/webcam/controls", (WebcamService webcam, CancellationToken ct) => webcam.ControlsAsync(ct));
        api.MapPost("/webcam/controls", async (WebcamControlRequest request, WebcamService webcam, CancellationToken ct) =>
        {
            try
            {
                await webcam.SetControlAsync(request.Name, request.Value, ct);
                return Results.NoContent();
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status409Conflict);
            }
        });
        api.MapPost("/webcam/controls/reset", (WebcamService webcam, CancellationToken ct) => ConflictOnRefusal(() => webcam.ResetControlsAsync(ct)));
        // MJPEG over HTTP: a plain <img> shows it live in any browser.
        api.MapGet("/webcam/stream", async (WebcamService webcam, HttpContext context) =>
        {
            var response = context.Response;
            response.ContentType = "multipart/x-mixed-replace; boundary=novaframe";
            response.Headers.CacheControl = "no-cache, no-store";
            var body = response.Body;
            try
            {
                await foreach (var frame in webcam.Watch(context.RequestAborted))
                {
                    await response.WriteAsync($"--novaframe\r\nContent-Type: {frame.ContentType}\r\nContent-Length: {frame.Data.Length}\r\n\r\n", context.RequestAborted);
                    await body.WriteAsync(frame.Data, context.RequestAborted);
                    await response.WriteAsync("\r\n", context.RequestAborted);
                    await body.FlushAsync(context.RequestAborted);
                }
            }
            catch (OperationCanceledException)
            {
                // the viewer went
            }
        });
        api.MapGet("/webcam/snapshot", async (WebcamService webcam, CancellationToken ct) =>
            await webcam.SnapshotAsync(ct) is { } frame
                ? Results.File(frame.Data, frame.ContentType, $"webcam-{DateTime.Now:yyyy-MM-dd_HH-mm-ss}{(frame.ContentType == "image/png" ? ".png" : ".jpg")}")
                : Results.Problem(webcam.Status.Error ?? "The webcam gave no picture", statusCode: StatusCodes.Status503ServiceUnavailable));

        // Equipment
        api.MapPost("/equipment/connect", async (EquipmentService equipment, GuiderService guider, ActivityLog log, CancellationToken ct) =>
        {
            try
            {
                await equipment.ConnectAsync(ct);
            }
            catch (Exception ex)
            {
                log.Error($"Could not connect to {equipment.Provider.Name}", ex);
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status502BadGateway);
            }

            // One button for everything: also have PHD2 connect its guide camera and mount.
            if (guider.Backend == "phd2" && guider.IsConnected && !guider.Status.EquipmentConnected)
            {
                try
                {
                    await guider.SetEquipmentConnectedAsync(true, ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    log.Error("PHD2 couldn't connect its equipment (check its profile)", ex);
                }
            }
            return Results.NoContent();
        });
        api.MapPost("/equipment/disconnect", async (EquipmentService equipment, GuiderService guider, ActivityLog log, CancellationToken ct) =>
        {
            if (guider.Backend == "nova") await guider.StopAsync(ct);
            else if (guider.IsConnected && guider.Status.EquipmentConnected)
            {
                try
                {
                    await guider.StopAsync(ct);
                    await guider.SetEquipmentConnectedAsync(false, ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    log.Error("Could not disconnect PHD2's equipment", ex);
                }
            }
            await equipment.DisconnectAsync(ct);
            return Results.NoContent();
        });

        api.MapPost("/site", (SiteRequest r, SiteService sites, CancellationToken ct) =>
            BadRequestOnArgument(() => sites.SaveAsync(new Site(r.Name, r.Latitude, r.Longitude, r.Elevation), r.OriginalName, ct)));
        // Sun protection: { "enabled": false } switches it off (keeping the degrees), { "degrees": 30 } sets the distance.
        api.MapPost("/site/sun", (SunAvoidanceRequest request, SiteService sites, CancellationToken ct) =>
            BadRequestOnArgument(async () =>
            {
                if (request.Degrees is { } degrees) await sites.SetSunAvoidanceAsync(degrees, ct);
                if (request.Enabled is { } enabled) await sites.SetSunProtectionAsync(enabled, ct);
            }));
        api.MapPost("/mount/settle", (SettleRequest request, SiteService sites, CancellationToken ct) =>
            BadRequestOnArgument(() => sites.SetSettleSecondsAsync(request.Seconds, ct)));
        // A site's own horizon: its points (none for a level one) and the margin kept clear above it.
        api.MapPost("/site/horizon", (HorizonRequest r, SiteService sites, CancellationToken ct) =>
            BadRequestOnArgument(() => sites.SetHorizonAsync(r.Name, r.Points ?? [], r.Margin, ct, r.Labels)));
        // Where the telescope points now (azimuth, altitude), for adding a horizon point at the top of a tree.
        api.MapGet("/site/horizon/scope", (SiteService sites) =>
            sites.ScopeDirection() is { Point: { } point } ? Results.Ok(point)
                : Results.Problem(sites.ScopeDirection().Problem, statusCode: StatusCodes.Status409Conflict));
        // Reads a horizon file (N.I.N.A., Stellarium: azimuth and altitude on each line) into points, without saving.
        api.MapPost("/site/horizon/parse", (HorizonFileRequest r) =>
        {
            try
            {
                return Results.Ok(LocalHorizon.Parse(r.Text ?? ""));
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });
        api.MapPost("/site/select", (SiteNameRequest r, SiteService sites, CancellationToken ct) =>
            BadRequestOnArgument(() => sites.SelectAsync(r.Name, ct)));
        api.MapPost("/site/delete", (SiteNameRequest r, SiteService sites, CancellationToken ct) =>
            BadRequestOnArgument(() => sites.DeleteAsync(r.Name, ct)));

        // Everything needed to find out what went wrong, in one zip (secrets and the sites' coordinates blanked).
        api.MapGet("/diagnostics", async (DiagnosticsService diagnostics, CancellationToken ct) =>
        {
            using var buffer = new MemoryStream();
            await diagnostics.WriteAsync(buffer, ct);
            return Results.File(buffer.ToArray(), "application/zip", diagnostics.FileName);
        });

        // All of NOVA's settings in one zip, and restoring one (NOVA then restarts to swap them in).
        api.MapGet("/backup", async (BackupService backup, CancellationToken ct) =>
        {
            using var buffer = new MemoryStream();
            await backup.WriteAsync(buffer, ct);
            return Results.File(buffer.ToArray(), "application/zip", backup.FileName);
        });
        api.MapPost("/backup/restore", async (HttpContext http, BackupService backup, CancellationToken ct) =>
        {
            // Guide darks and sequences can take a backup past the usual request size.
            if (http.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } size)
                size.MaxRequestBodySize = 500_000_000;
            try
            {
                var info = await backup.StageAsync(http.Request.Body, ct);
                backup.RestartSoon();
                return Results.Ok(new { info, restarting = BackupService.CanRestartItself });
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });

        // Equipment profiles (status: equipmentProfiles in /status)
        api.MapPost("/equipment/profiles", (EquipmentProfileRequest request, EquipmentProfileService profiles) =>
        {
            try
            {
                return Results.Ok(profiles.Save(request.Name, request.OriginalName));
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });
        api.MapPost("/equipment/profiles/load", async (EquipmentProfileRequest request, EquipmentProfileService profiles, CancellationToken ct) =>
        {
            try
            {
                await profiles.LoadAsync(request.Name, ct);
                return Results.NoContent();
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status409Conflict);
            }
        });
        api.MapPost("/equipment/profiles/delete", (EquipmentProfileRequest request, EquipmentProfileService profiles) =>
        {
            try
            {
                profiles.Delete(request.Name);
                return Results.NoContent();
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });
        // ZWO mounts over Bluetooth (status: mountBluetooth in /status)
        api.MapPost("/mount/bluetooth", async (MountBluetoothRequest request, MountBluetoothService bluetooth, CancellationToken ct) =>
        {
            try
            {
                await bluetooth.SetAsync(request.Enabled, request.Mount, request.Address, ct);
                return Results.NoContent();
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
            catch (InvalidOperationException ex)
            {
                // Saved; only reconnecting the mount the new way failed.
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status502BadGateway);
            }
        });
        api.MapPost("/mount/bluetooth/scan", async (MountBluetoothService bluetooth, CancellationToken ct) =>
        {
            try
            {
                return Results.Ok(await bluetooth.ScanAsync(ct));
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status409Conflict);
            }
        });

        api.MapPost("/equipment/select", async (SelectDeviceRequest request, EquipmentService equipment,
            ImagingService imaging, CancellationToken ct) =>
        {
            if (request.Kind == DeviceKind.Camera && imaging.IsBusy)
                return Results.Problem("Can't change camera during an exposure", statusCode: StatusCodes.Status409Conflict);
            try
            {
                await equipment.SelectAsync(request.Kind, string.IsNullOrWhiteSpace(request.Name) ? null : request.Name, ct);
                return Results.NoContent();
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });

        // Raw driver settings ("everything the driver exposes")
        api.MapGet("/devices/{device}/properties", (string device, EquipmentService equipment) =>
            equipment.Provider.Settings is { } settings
                ? Results.Ok(settings.GetProperties(device))
                : Results.Problem("Driver settings need an INDI backend", statusCode: StatusCodes.Status404NotFound));
        api.MapPost("/devices/{device}/properties/{property}", async (string device, string property,
            SetPropertyRequest request, EquipmentService equipment, CameraRestoreService restore, ActivityLog log, CancellationToken ct) =>
        {
            if (equipment.Provider.Settings is not { } settings)
                return Results.Problem("Driver settings need an INDI backend", statusCode: StatusCodes.Status404NotFound);
            try
            {
                await settings.SetPropertyAsync(device, property, request.Values, ct);
                restore.Changed(device, property, request.Values);
                log.Info($"{device}: set {property} {string.Join(", ", request.Values.Select(v => $"{v.Key}={v.Value}"))}");
                return Results.NoContent();
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });

        // A camera's settings to put back whenever it connects.
        api.MapGet("/devices/{device}/restore", (string device, CameraRestoreService restore) => restore.Info(device));
        api.MapPost("/devices/{device}/restore", (string device, RestoreSettingRequest request, CameraRestoreService restore) =>
        {
            try
            {
                restore.Set(device, request.Property, request.Restore);
                return Results.NoContent();
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });

        // 12- or 24-hour times on every browser ("auto": each browser's language decides).
        api.MapPost("/display/clock", (ClockFormatRequest request, DisplaySettingsService display) =>
        {
            try
            {
                display.SetClock(request.Clock);
                return Results.NoContent();
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });

        api.MapPost("/equipment/nickname", (NicknameRequest request, NicknameService nicknames) =>
        {
            try
            {
                nicknames.Set(request.Device, request.Nickname);
                return Results.NoContent();
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });
        api.MapPost("/optics", (OpticsRequest request, OpticsService optics, CancellationToken ct) =>
            BadRequestOnArgument(() => optics.SavePresetAsync(request.Camera,
                new OpticsPreset(request.Name, request.FocalLength, request.Aperture), request.OriginalName, ct)));
        api.MapPost("/optics/select", (OpticsPresetRequest request, OpticsService optics, CancellationToken ct) =>
            BadRequestOnArgument(() => optics.SelectPresetAsync(request.Camera, request.Name, ct)));
        api.MapPost("/optics/delete", (OpticsPresetRequest request, OpticsService optics, CancellationToken ct) =>
            BadRequestOnArgument(() => optics.DeletePresetAsync(request.Camera, request.Name, ct)));
        // Where frames are saved: the mini PC or a USB drive.
        api.MapGet("/storage", (StorageService storage) => storage.Status);
        api.MapPost("/storage/target", (StorageTargetRequest request, StorageService storage, CancellationToken ct) =>
            BadRequestOnArgument(() => storage.SetTargetAsync(request.Target, request.Device, ct)));
        api.MapPost("/storage/eject", (StorageService storage, CancellationToken ct) => ConflictOnRefusal(async () =>
        {
            try
            {
                await storage.EjectAsync(ct);
            }
            catch (IOException ex)
            {
                throw new InvalidOperationException($"Couldn't eject the drive: {ex.Message}");
            }
        }));
        api.MapPost("/storage/copy", (StorageCopyRequest request, StorageService storage) =>
        {
            try
            {
                storage.StartCopy(request.Night);
                return Results.Accepted();
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status409Conflict);
            }
        });
        api.MapPost("/storage/copy/cancel", (StorageService storage) =>
        {
            storage.CancelCopy();
            return Results.NoContent();
        });
        // Cameras set up before they connect: added by name, their sensor typed in, forgotten when no longer used.
        api.MapPost("/optics/camera", (CameraNameRequest request, OpticsService optics) =>
            BadRequestOnArgument(() =>
            {
                optics.AddCamera(request.Camera);
                return Task.CompletedTask;
            }));
        api.MapPost("/optics/camera/forget", (CameraNameRequest request, OpticsService optics) =>
            BadRequestOnArgument(() =>
            {
                optics.ForgetCamera(request.Camera);
                return Task.CompletedTask;
            }));
        api.MapPost("/optics/sensor", (CameraSensorRequest request, OpticsService optics) =>
            BadRequestOnArgument(() =>
            {
                optics.SetSensor(request.Camera, request.Width, request.Height, request.PixelSize);
                return Task.CompletedTask;
            }));
        api.MapPost("/camera/defaults", (CameraDefaultsRequest request, OpticsService optics) =>
            BadRequestOnArgument(() =>
            {
                optics.SetConnectDefaults(request.Camera, request.Gain, request.Offset);
                return Task.CompletedTask;
            }));

        // Camera
        api.MapPost("/camera/settings", async (CameraSettingsUpdate update, EquipmentService equipment,
            ImagingService imaging, ActivityLog log, CancellationToken ct) =>
        {
            if (equipment.Camera is not { IsConnected: true } camera)
                return Results.Problem("No camera connected", statusCode: StatusCodes.Status409Conflict);
            // Cooling can change any time; anything that alters the frame waits for the exposure to end.
            var altersFrame = update.Gain is not null || update.Offset is not null || update.Binning is not null || update.FrameType is not null;
            if (altersFrame && imaging.IsBusy)
                return Results.Problem("Can't change that during an exposure", statusCode: StatusCodes.Status409Conflict);
            try
            {
                await camera.ApplyAsync(update, ct);
                log.Info($"{camera.Name}: {Describe(update)}");
                return Results.NoContent();
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });
        api.MapPost("/camera/expose", (ExposeRequest request, ImagingService imaging) =>
            imaging.TryStartExposure(request.Duration, request.Save, out var error)
                ? Results.Accepted()
                : Results.Problem(error, statusCode: StatusCodes.Status409Conflict));
        api.MapPost("/camera/abort", (ImagingService imaging) =>
        {
            imaging.Abort();
            return Results.NoContent();
        });

        // Images
        // ?mode=mono | auto | RGGB | BGGR | GRBG | GBRG, &stretch=false for linear, &size=1600 (longest side; 0 = full).
        // &bg= &black= &white= adjust the stretch (StretchSettings; the automatic one when left out).
        // The rendering actually used is in X-Nova-Preview; X-Nova-Levels has each colour's sky and noise ("sky,noise;…"),
        // which the page needs to stretch the picture further itself.
        // ?id= picks an image in the history (the latest when it's not given, or gone).
        api.MapGet("/images/latest/preview.png", async (string? mode, bool? stretch, int? size, int? id,
            double? bg, double? black, double? white, ImagingService imaging, HttpResponse response) =>
        {
            try
            {
                if (await imaging.GetPreviewAsync(mode, stretch ?? true, size, id, StretchSettings.From(bg, black, white)) is not { } preview) return Results.NotFound();
                response.Headers["X-Nova-Preview"] = preview.Mode;
                SendLevels(response, preview.Levels);
                return Results.File(preview.Png, "image/png");
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });
        // Live stacking (status: liveStack in /status). key: a stack's key (the current one when left out).
        api.MapPost("/livestack", (LiveStackRequest request, LiveStackService stacks) =>
        {
            stacks.SetEnabled(request.Enabled);
            return Results.NoContent();
        });
        api.MapGet("/livestack/preview.png", (string? key, int? size, double? bg, double? black, double? white, LiveStackService stacks, HttpResponse response) =>
        {
            try
            {
                if (stacks.Preview(key, Math.Clamp(size ?? 1600, 200, 8192), StretchSettings.From(bg, black, white)) is not { } preview)
                    return Results.NotFound();
                SendLevels(response, preview.Levels);
                return Results.File(preview.Png, "image/png");
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });
        api.MapPost("/livestack/reset", (LiveStackKeyRequest request, LiveStackService stacks) =>
        {
            stacks.Reset(request.Key);
            return Results.NoContent();
        });
        api.MapPost("/livestack/save", async (LiveStackKeyRequest request, LiveStackService stacks) =>
            await stacks.SaveAsync(request.Key) is { } path ? Results.Ok(new { path }) : Results.Problem("There's no stack to save yet", statusCode: StatusCodes.Status409Conflict));

        // Open a FITS file as the latest image: the raw file is the request body (up to 1 GB), name in ?name=.
        api.MapPost("/images/open", async (HttpContext http, string? name, ImagingService imaging, CancellationToken ct) =>
        {
            if (http.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
                limit.MaxRequestBodySize = 1L << 30; // full-frame FITS are often 50-120 MB
            using var body = new MemoryStream();
            await http.Request.Body.CopyToAsync(body, ct);
            if (body.Length == 0) return Results.Problem("No file sent", statusCode: StatusCodes.Status400BadRequest);
            try
            {
                return Results.Ok(await imaging.OpenAsync(body.ToArray(), Path.GetFileName(name ?? "image.fits"), ct));
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });
        // The image folders on the mini PC (and a mounted USB drive): browse them (FITS only, or ?all=true for every
        // file), open a FITS file from there, or download any file (?inline=true shows a picture in the browser).
        api.MapGet("/files", async (string? root, string? path, bool? all, StorageService storage, CancellationToken ct) =>
        {
            try
            {
                return Results.Ok(await storage.BrowseAsync(root ?? "local", path, all == true, ct));
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });
        api.MapGet("/files/download", (string? root, string? path, bool? inline, StorageService storage) =>
        {
            try
            {
                var file = storage.AnyFile(root ?? "local", path ?? "");
                return Results.File(file.FullName, StorageService.ContentTypeOf(file.Name), inline == true ? null : file.Name, enableRangeProcessing: true);
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });
        // A small preview of a FITS file in the image folders (made once, then kept).
        api.MapGet("/files/thumbnail", async (string? root, string? path, FileBrowserService files, CancellationToken ct) =>
        {
            try
            {
                return await files.ThumbnailAsync(root ?? "local", path ?? "", ct) is { } png ? Results.File(png, "image/png") : Results.NotFound();
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });
        // Delete a file, or a folder and everything in it, with NOVA's password (asked every time).
        api.MapPost("/files/delete", async (DeleteFileRequest request, FileBrowserService files, CancellationToken ct) =>
        {
            try
            {
                return Results.Ok(await files.DeleteAsync(request.Root ?? "local", request.Path ?? "", request.Password, ct));
            }
            catch (UnauthorizedAccessException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status403Forbidden);
            }
            catch (Exception ex) when (ex is ArgumentException or IOException)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });
        api.MapPost("/images/open-file", async (OpenFileRequest request, StorageService storage, ImagingService imaging, CancellationToken ct) =>
        {
            try
            {
                var file = storage.FitsFile(request.Root, request.Path);
                return Results.Ok(await imaging.OpenAsync(await File.ReadAllBytesAsync(file.FullName, ct), file.Name, ct));
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });
        // Named catalog stars in the latest image (needs a plate solve of it): ?count= brightest, default 40.
        api.MapGet("/images/latest/annotations", (int? count, int? id, PlateSolveService solver) =>
            solver.Annotate(Math.Clamp(count ?? 40, 1, 500), id) is { } annotations
                ? Results.Ok(annotations)
                : Results.Problem("Plate solve the image first", statusCode: StatusCodes.Status404NotFound));
        api.MapGet("/images/latest/frame", (int? id, PlateSolveService solver) =>
            solver.Frame(id) is { } frame ? Results.Ok(frame) : Results.NotFound());
        api.MapGet("/images/latest/stars", (int? id, ImagingService imaging) =>
            imaging.StarsOf(id) is { } stars ? Results.Ok(stars) : Results.NotFound());
        api.MapGet("/images/latest/header", (int? id, ImagingService imaging) =>
            imaging.HeaderOf(id) is { } header ? Results.Ok(header) : Results.NotFound());
        api.MapGet("/images/latest/fits", (int? id, ImagingService imaging) =>
            imaging.FitsOf(id) is { } fits ? Results.File(fits, "application/fits", imaging.FileNameOf(id)) : Results.NotFound());

        // The optional password: whether one is set and this browser is signed in; sign in and out; set, change or
        // remove it (the current password is needed while one is set).
        api.MapGet("/auth", (HttpContext context, PasswordService password) => Results.Ok(password.Status(context.User)));
        api.MapPost("/auth/login", async (PasswordRequest request, HttpContext context, PasswordService password, CancellationToken ct) =>
        {
            if (!await password.CheckAsync(request.Password, ct))
                return Results.Problem("That's not the password", statusCode: StatusCodes.Status401Unauthorized);
            if (password.PasswordSet)
                await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, password.Principal(),
                    new AuthenticationProperties { IsPersistent = true });
            return Results.NoContent();
        });
        api.MapPost("/auth/logout", async (HttpContext context) =>
        {
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.NoContent();
        });
        api.MapPost("/auth/password", async (ChangePasswordRequest request, HttpContext context, PasswordService password, CancellationToken ct) =>
        {
            if (password.PasswordSet && !await password.CheckAsync(request.Current, ct))
                return Results.Problem("The current password isn't right", statusCode: StatusCodes.Status400BadRequest);
            try
            {
                password.Set(request.New);
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
            // This browser stays signed in with the new password; every other one has to sign in again.
            if (password.PasswordSet)
                await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, password.Principal(),
                    new AuthenticationProperties { IsPersistent = true });
            else
                await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.NoContent();
        });

        // Notifications to your phone through ntfy: the settings (the token is never sent back), and a test message.
        api.MapGet("/notifications", (NotificationService notifications) => Results.Ok(notifications.View));
        api.MapPost("/notifications", (NotificationsRequest request, NotificationService notifications) =>
        {
            try
            {
                notifications.Save(request.Settings, request.Token);
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
            return Results.Ok(notifications.View);
        });
        api.MapPost("/notifications/test", async (NotificationService notifications, CancellationToken ct) =>
            await notifications.SendAsync(NotificationKind.Test, "NOVA test", "Notifications from NOVA reach this phone.", ct) is { } problem
                ? Results.Problem($"Couldn't send it: {problem}", statusCode: StatusCodes.Status502BadGateway)
                : Results.NoContent());

        // The first-run guide: what the mini PC is missing, and whether the guide is put away.
        api.MapGet("/setup", (SetupGuideService setup) => Results.Ok(setup.Check()));
        api.MapPost("/setup/hidden", (SetupHiddenRequest request, SetupGuideService setup) =>
        {
            setup.SetHidden(request.Hidden);
            return Results.NoContent();
        });

        // Which INDI drivers indiserver runs (saved to indi.env, started and stopped now when possible).
        api.MapGet("/drivers", (DriverSetupService drivers) => Results.Ok(drivers.Setup()));
        api.MapPost("/drivers", async (DriversRequest request, DriverSetupService drivers, CancellationToken ct) =>
        {
            try
            {
                return Results.Ok(await drivers.ApplyAsync(request.Drivers, ct));
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status409Conflict);
            }
        });

        // Restart one running driver, so it looks for its devices again (one switched on after it started).
        api.MapPost("/drivers/{driver}/restart", async (string driver, DriverSetupService drivers, CancellationToken ct) =>
        {
            if (drivers.IsBusy(driver))
                return Results.Problem($"{driver} is taking a frame: restart it when the frame is done", statusCode: StatusCodes.Status409Conflict);
            return await drivers.RestartAsync(driver, "Restart pressed in Drivers", ct)
                ? Results.NoContent()
                : Results.Problem($"Can't restart {driver} now: it has to be ticked, installed and running under NOVA's indiserver",
                    statusCode: StatusCodes.Status409Conflict);
        });

        // The image history: thumbnails, how many to keep, pins.
        api.MapGet("/images/{id:int}/thumbnail.png", (int id, ImagingService imaging, HttpResponse response) =>
        {
            if (imaging.ThumbnailOf(id) is not { } png) return Results.NotFound();
            response.Headers.CacheControl = "private, max-age=86400"; // an image never changes
            return Results.File(png, "image/png");
        });
        api.MapPost("/images/history", (HistorySizeRequest request, ImagingService imaging) =>
            BadRequestOnArgument(() =>
            {
                imaging.SetHistorySize(request.Size);
                return Task.CompletedTask;
            }));
        api.MapPost("/images/{id:int}/pin", (int id, PinRequest request, ImagingService imaging) =>
            BadRequestOnArgument(() =>
            {
                imaging.Pin(id, request.Pinned);
                return Task.CompletedTask;
            }));

        MapFocuser(api);
        api.MapStellarium();
        api.MapTargets();
        api.MapPhd2Screen(app);
        MapAccessories(api);

        // Mount. Targets are J2000 (catalogue coordinates); the mount is sent JNow.
        api.MapPost("/mount/slew", async (SlewRequest request, EquipmentService equipment, SiteService sites,
            ImagingService imaging, SequencerService sequencer) =>
        {
            if (ManualMoveLock(imaging, sequencer) is { } locked) return Results.Problem(locked, statusCode: StatusCodes.Status409Conflict);
            if (!TryParseTarget(request, out var target, out var problem)) return problem;
            await sites.EnsureMountLocationAsync();
            if (sites.BelowHorizon(target) is { } low) return Results.Problem(low, statusCode: StatusCodes.Status409Conflict);
            if (sites.NearSun(target) is { } sun) return Results.Problem(sun, statusCode: StatusCodes.Status409Conflict);
            return OperationResult(equipment.StartMountOperation($"Slewing to {target} (J2000)",
                (m, ct) => sites.ManualSlewAsync(m, Precession.J2000ToJNow(target, DateTime.UtcNow), ct), out var error), error);
        });
        api.MapPost("/mount/motion", async (MotionRequest request, MountMotionService motion, ImagingService imaging,
            SequencerService sequencer, CancellationToken ct) =>
        {
            try
            {
                // Stopping is always allowed; starting a move isn't while an image or a sequence would be spoiled.
                if (request is { Move: true } && ManualMoveLock(imaging, sequencer) is { } locked)
                    return Results.Problem(locked, statusCode: StatusCodes.Status409Conflict);
                if (request is { Move: true, Direction: { } direction }) await motion.MoveAsync(direction, ct);
                else await motion.StopAsync(request.Direction, ct);
                return Results.NoContent();
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status409Conflict);
            }
        });
        api.MapPost("/mount/rate", (SlewRateRequest request, MountMotionService motion, CancellationToken ct) =>
            BadRequestOnArgument(() => motion.SetRateAsync(request.Name, ct)));
        api.MapPost("/mount/center", async (SlewRequest request, PlateSolveService solver, SiteService sites,
            ImagingService imaging, SequencerService sequencer) =>
        {
            if (ManualMoveLock(imaging, sequencer) is { } locked) return Results.Problem(locked, statusCode: StatusCodes.Status409Conflict);
            if (!TryParseTarget(request, out var target, out var problem)) return problem;
            await sites.EnsureMountLocationAsync();
            if (sites.BelowHorizon(target) is { } low) return Results.Problem(low, statusCode: StatusCodes.Status409Conflict);
            if (sites.NearSun(target) is { } sun) return Results.Problem(sun, statusCode: StatusCodes.Status409Conflict);
            return OperationResult(solver.StartCentering(target, out var error), error);
        });

        // Turning the camera by hand to the planned rotation (no rotator): measure, ask, check again.
        api.MapPost("/rotation/match", async (RotationMatchRequest request, PlateSolveService solver, SiteService sites,
            ImagingService imaging, SequencerService sequencer) =>
        {
            if (ManualMoveLock(imaging, sequencer) is { } locked) return Results.Problem(locked, statusCode: StatusCodes.Status409Conflict);
            if (!double.IsFinite(request.Angle)) return Results.Problem("Invalid angle", statusCode: StatusCodes.Status400BadRequest);
            if (!TryParseTarget(new SlewRequest(request.Ra, request.Dec), out var target, out var problem)) return problem;
            await sites.EnsureMountLocationAsync();
            return OperationResult(solver.StartMatchingRotation(target, request.Angle, out var error), error);
        });
        api.MapPost("/rotation/turned", (PlateSolveService solver) =>
            solver.RotationTurned() ? Results.NoContent() : Results.Problem("Nothing is waiting for the camera to be turned", statusCode: StatusCodes.Status409Conflict));
        api.MapPost("/rotation/keep", (PlateSolveService solver) =>
            solver.KeepRotation() ? Results.NoContent() : Results.Problem("Nothing is waiting for the camera to be turned", statusCode: StatusCodes.Status409Conflict));
        api.MapPost("/rotation/cancel", (PlateSolveService solver) =>
        {
            solver.CancelRotation();
            return Results.NoContent();
        });

        // Plate solving
        api.MapPost("/solve", async (int? id, PlateSolveService solver, CancellationToken ct) =>
        {
            try
            {
                return Results.Ok(await solver.SolveLatestAsync(ct, imageId: id));
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status409Conflict);
            }
        });
        api.MapPost("/solve/sync", (PlateSolveService solver, CancellationToken ct) =>
            ConflictOnRefusal(() => solver.SyncToLastAsync(ct)));
        api.MapPost("/mount/park", (EquipmentService equipment, GuiderService guider) =>
            OperationResult(equipment.StartMountOperation("Parking", async (m, ct) =>
            {
                await guider.StopBeforeAsync("parking", ct);
                await m.ParkAsync(ct);
            }, out var error), error));
        api.MapPost("/mount/unpark", (EquipmentService equipment, ObservatoryService observatory) =>
            observatory.UnparkBlocked() is { } blocked
                ? Results.Problem(blocked, statusCode: StatusCodes.Status409Conflict)
                : OperationResult(equipment.StartMountOperation("Unparking", (m, ct) => m.UnparkAsync(ct), out var error), error));
        api.MapPost("/mount/abort", async (EquipmentService equipment, PlateSolveService solver, CancellationToken ct) =>
        {
            solver.CancelCentering();
            await equipment.AbortMountAsync(ct);
            return Results.NoContent();
        });
    }

    private static void MapFocuser(RouteGroupBuilder api)
    {
        // Moves by hand take up backlash like every other move (the autofocus settings' Backlash and Approach).
        api.MapPost("/focuser/move", (FocuserMoveRequest request, EquipmentService equipment, AutofocusService autofocus) =>
        {
            if (equipment.Focuser is { IsConnected: true } f && f.MaxPosition > f.MinPosition
                && (request.Position < f.MinPosition || request.Position > f.MaxPosition))
                return Results.Problem($"Position must be between {f.MinPosition} and {f.MaxPosition}", statusCode: StatusCodes.Status400BadRequest);
            return OperationResult(equipment.StartFocuserOperation($"Focuser to {request.Position}",
                (focuser, ct) => FocuserMoves.MoveToAsync(focuser, request.Position, autofocus.Settings.Backlash, autofocus.Settings.Approach, ct),
                out var error), error);
        });
        api.MapPost("/focuser/step", (FocuserStepRequest request, EquipmentService equipment, AutofocusService autofocus) =>
            OperationResult(equipment.StartFocuserOperation(
                $"Focuser {(request.Steps < 0 ? "in" : "out")} {Math.Abs(request.Steps)} steps",
                (focuser, ct) => FocuserMoves.MoveRelativeAsync(focuser, request.Steps, autofocus.Settings.Backlash, autofocus.Settings.Approach, ct),
                out var error), error));
        api.MapPost("/focuser/presets", (FocusPresetRequest request, FocusPresetService presets, EquipmentService equipment) =>
            BadRequestOnArgument(() =>
            {
                var position = request.Position
                    ?? (equipment.Provider.GetFocuser(request.Focuser) is { IsConnected: true, IsMoving: false } f
                        ? f.Position
                        : throw new ArgumentException($"{request.Focuser} isn't connected, or is still moving"));
                presets.Save(request.Focuser, new FocusPreset(request.Name, position), request.OriginalName);
                return Task.CompletedTask;
            }));
        api.MapPost("/focuser/presets/delete", (FocusPresetDeleteRequest request, FocusPresetService presets) =>
            BadRequestOnArgument(() =>
            {
                presets.Delete(request.Focuser, request.Name);
                return Task.CompletedTask;
            }));
        // The mini PC itself.
        api.MapPost("/system/restart", async (PowerRequest request, PowerService power, CancellationToken ct) =>
            await power.ShutdownAsync(reboot: true, request.Park, request.CoolerOff, ct) is { } problem
                ? Results.Problem(problem, statusCode: StatusCodes.Status409Conflict)
                : Results.Accepted());
        api.MapPost("/system/shutdown", async (PowerRequest request, PowerService power, CancellationToken ct) =>
            await power.ShutdownAsync(reboot: false, request.Park, request.CoolerOff, ct) is { } problem
                ? Results.Problem(problem, statusCode: StatusCodes.Status409Conflict)
                : Results.Accepted());
        // The mini PC's clock, which the page compares with its own device's, and setting it from that (no internet).
        api.MapGet("/system/clock", (ClockService clock, CancellationToken ct) => clock.StatusAsync(ct));
        api.MapPost("/system/clock", async (ClockRequest request, ClockService clock, CancellationToken ct) =>
            await clock.SetAsync(request.Utc, ct) is { } problem
                ? Results.Problem(problem, statusCode: StatusCodes.Status409Conflict)
                : Results.NoContent());
        // Whether a newer release is out (asked of GitHub daily): it only tells; updating is "nova update".
        api.MapGet("/system/update", (UpdateCheckService updates) => updates.Status);
        api.MapPost("/system/update/check", async (UpdateCheckService updates, CancellationToken ct) => await updates.CheckAsync(ct));
        // Install the newest release from the page (nova-update@vX.Y.Z.service); not while NOVA is in the middle of
        // something, as the installer restarts it.
        api.MapPost("/system/update/install", async (UpdateInstallRequest request, UpdateCheckService updates, SequencerService sequencer,
            ImagingService imaging, AutofocusService autofocus, PolarAlignmentService polar, FlatsService flats, CancellationToken ct) =>
        {
            var busy = new[]
            {
                sequencer.Running ? "the sequence" : null, imaging.IsBusy ? "the exposure" : null,
                autofocus.Running ? "autofocus" : null, polar.Running ? "polar alignment" : null, flats.Running ? "flats" : null,
            }.OfType<string>().ToList();
            if (busy.Count > 0)
                return Results.Problem($"NOVA restarts to update: wait until {string.Join(" and ", busy)} {(busy.Count == 1 ? "is" : "are")} done, or stop {(busy.Count == 1 ? "it" : "them")}",
                    statusCode: StatusCodes.Status409Conflict);
            try
            {
                await updates.InstallAsync(request.Version ?? "", ct);
                return Results.Ok(updates.Status);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status409Conflict);
            }
        });
        api.MapPost("/system/update/settings", (UpdateSettingsRequest request, UpdateCheckService updates) =>
        {
            updates.SetEnabled(request.Enabled);
            return updates.Status;
        });
        // The Wi-Fi hotspot fallback: its name and password (for the signed-in page only), and starting or stopping it.
        api.MapGet("/hotspot", (HotspotService hotspot) => new { status = hotspot.Status, settings = hotspot.Settings });
        api.MapPost("/hotspot/settings", (HotspotSettings settings, HotspotService hotspot) =>
        {
            try
            {
                hotspot.UpdateSettings(settings);
                return Results.NoContent();
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status409Conflict);
            }
        });
        api.MapPost("/hotspot/start", (HotspotService hotspot, CancellationToken ct) => ConflictOnRefusal(() => hotspot.StartHotspotAsync(ct)));
        api.MapPost("/hotspot/stop", (HotspotService hotspot, CancellationToken ct) => ConflictOnRefusal(() => hotspot.StopHotspotAsync(ct)));

        // Sequencer: saved sequences, and running one.
        api.MapGet("/sequences", (SequencerService sequencer) => sequencer.SavedNames());
        api.MapGet("/sequences/{name}", (string name, SequencerService sequencer) =>
            sequencer.Load(name) is { } sequence ? Results.Json(sequence, Sequence.Json) : Results.NotFound());
        api.MapPost("/sequences", (Sequence sequence, SequencerService sequencer) =>
            BadRequestOnArgument(() =>
            {
                sequencer.Save(sequence);
                return Task.CompletedTask;
            }));
        api.MapPost("/sequences/delete", (SequenceNameRequest request, SequencerService sequencer) =>
            BadRequestOnArgument(() =>
            {
                sequencer.Delete(request.Name);
                return Task.CompletedTask;
            }));
        api.MapGet("/imaging-presets", (ImagingPresetService presets) => Results.Json(presets.All, Sequence.Json));
        api.MapPost("/imaging-presets", (ImagingPreset preset, ImagingPresetService presets) =>
            BadRequestOnArgument(() =>
            {
                presets.Save(preset);
                return Task.CompletedTask;
            }));
        api.MapPost("/imaging-presets/delete", (SequenceNameRequest request, ImagingPresetService presets) =>
            BadRequestOnArgument(() =>
            {
                presets.Delete(request.Name);
                return Task.CompletedTask;
            }));
        // A plan as a file: made from what's on the page, and read back (checked, but neither saved nor started).
        api.MapPost("/sequences/export", (Sequence sequence) =>
        {
            try
            {
                return Results.File(System.Text.Encoding.UTF8.GetBytes(PlanFile.Write(sequence)), "application/json", PlanFile.FileName(sequence));
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });
        api.MapPost("/sequences/parse", (PlanFileRequest r) =>
        {
            try
            {
                return Results.Json(PlanFile.Parse(r.Text ?? ""), Sequence.Json);
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });
        api.MapPost("/sequence/start", (Sequence sequence, SequencerService sequencer) =>
            OperationResult(sequencer.Start(sequence, out var error), error));
        api.MapPost("/sequence/pause", (SequencerService sequencer) =>
        {
            sequencer.Pause();
            return Results.NoContent();
        });
        api.MapPost("/sequence/resume", (SequencerService sequencer) =>
        {
            sequencer.Resume();
            return Results.NoContent();
        });
        // While it runs: the refocus triggers and the end-of-night steps (the rest is fixed once it starts).
        api.MapPost("/sequence/live", (SequenceLiveRequest request, SequencerService sequencer) =>
        {
            try
            {
                sequencer.UpdateLiveSettings(request.Autofocus, request.End);
                return Results.NoContent();
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status409Conflict);
            }
        });
        api.MapPost("/sequence/count", (SequenceCountRequest request, SequencerService sequencer) =>
        {
            try
            {
                sequencer.SetCount(request.Target, request.Row, request.Count);
                return Results.NoContent();
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status409Conflict);
            }
        });
        api.MapPost("/sequence/skip-target", (SequencerService sequencer) =>
        {
            sequencer.SkipTarget();
            return Results.NoContent();
        });
        api.MapPost("/sequence/skip", (SequencerService sequencer) =>
        {
            sequencer.Skip();
            return Results.NoContent();
        });
        api.MapPost("/sequence/abort", (SequencerService sequencer) =>
        {
            sequencer.Abort();
            return Results.NoContent();
        });

        api.MapPost("/polar/start", (PolarAlignmentService polar) => OperationResult(polar.Start(out var error), error));
        api.MapPost("/polar/continue", (PolarAlignmentService polar) =>
            polar.Continue() ? Results.NoContent() : Results.Problem("Not waiting for RA to be turned", statusCode: StatusCodes.Status409Conflict));
        api.MapPost("/polar/stop", (PolarAlignmentService polar) =>
        {
            polar.Stop();
            return Results.NoContent();
        });
        api.MapPost("/polar/settings", (PolarAlignmentSettings settings, PolarAlignmentService polar) =>
            polar.UpdateSettings(settings) is { } problem
                ? Results.Problem(problem, statusCode: StatusCodes.Status400BadRequest)
                : Results.NoContent());
        api.MapPost("/simulator/polar-knobs", (KnobRequest request, PolarAlignmentService polar) =>
            polar.TurnSimulatorKnobs(request.Altitude, request.Azimuth) is { } problem
                ? Results.Problem(problem, statusCode: StatusCodes.Status409Conflict)
                : Results.NoContent());
        api.MapPost("/autofocus/start", (AutofocusService autofocus) =>
            OperationResult(autofocus.Start(out var error), error));
        api.MapPost("/autofocus/cancel", (AutofocusService autofocus) =>
        {
            autofocus.Cancel();
            return Results.NoContent();
        });
        api.MapPost("/autofocus/settings", (AutofocusSettings settings, AutofocusService autofocus) =>
            autofocus.UpdateSettings(settings) is { } problem
                ? Results.Problem(problem, statusCode: StatusCodes.Status400BadRequest)
                : Results.NoContent());
        // Flats with a panel put on by hand: start, then answer what it asks (panel on, dimmer, covered…).
        api.MapPost("/flats/start", (FlatsRequest request, FlatsService flats, SequencerService sequencer) =>
            sequencer.Running
                ? Results.Problem("A sequence is running: it takes its own flats", statusCode: StatusCodes.Status409Conflict)
                : OperationResult(flats.Start(request, out var error), error));
        api.MapPost("/flats/continue", (FlatsService flats) =>
            flats.Continue() ? Results.NoContent() : Results.Problem("The flats aren't waiting for anything", statusCode: StatusCodes.Status409Conflict));
        api.MapPost("/flats/skip", (FlatsService flats) =>
            flats.Skip() ? Results.NoContent() : Results.Problem("The flats aren't waiting for anything", statusCode: StatusCodes.Status409Conflict));
        api.MapPost("/flats/cancel", (FlatsService flats) =>
        {
            flats.Cancel();
            return Results.NoContent();
        });
        api.MapPost("/flats/settings", (FlatsSettings settings, FlatsService flats) =>
            settings.Validate() is { } problem
                ? Results.Problem(problem, statusCode: StatusCodes.Status400BadRequest)
                : Run(() => flats.UpdateSettings(settings)));
        api.MapPost("/focuser/halt", async (EquipmentService equipment, CancellationToken ct) =>
        {
            await equipment.HaltFocuserAsync(ct);
            return Results.NoContent();
        });
    }

    private static void MapAccessories(RouteGroupBuilder api)
    {
        api.MapPost("/filterwheel/move", (FilterWheelMoveRequest request, EquipmentService equipment, FocusOffsetService offsets) =>
        {
            var name = equipment.FilterWheel?.Names.ElementAtOrDefault(request.Slot - 1) ?? $"slot {request.Slot}";
            return OperationResult(equipment.StartFilterWheelOperation($"Filter {name}",
                (wheel, ct) => offsets.ChangeFilterAsync(wheel, request.Slot, ct), out var error), error);
        });

        // Filter names, kept by NOVA too, so they can be set with the wheel away.
        api.MapPost("/filterwheel/names", (FilterNamesRequest request, FilterNameService names, CancellationToken ct) =>
            BadRequestOnArgument(() => names.SetNamesAsync(request.Wheel, request.Names, ct)));
        api.MapPost("/filterwheel/forget", (FilterWheelRequest request, FilterNameService names) =>
            BadRequestOnArgument(() =>
            {
                names.Forget(request.Wheel);
                return Task.CompletedTask;
            }));

        // Per-filter focus offsets: typed in, or measured by autofocusing on each filter.
        api.MapPost("/focuser/offsets", (FocusOffsetsRequest request, FocusOffsetService offsets) =>
        {
            try
            {
                offsets.Save(request.Focuser, request.Enabled, request.Reference, request.Offsets);
                return Results.NoContent();
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });
        api.MapPost("/focuser/offsets/measure", (MeasureOffsetsRequest? request, FocusOffsetService offsets) =>
            offsets.StartMeasure(out var error, request?.Passes ?? FocusOffsetService.DefaultPasses)
                ? Results.Accepted()
                : Results.Problem(error, statusCode: StatusCodes.Status409Conflict));
        api.MapPost("/focuser/offsets/cancel", (FocusOffsetService offsets) =>
        {
            offsets.CancelMeasure();
            return Results.NoContent();
        });

        // The flat panel: its light (and brightness), and the cover of a flip-flat.
        api.MapPost("/flatpanel/light", (FlatPanelLightRequest request, EquipmentService equipment) =>
            OperationResult(equipment.StartFlatPanelOperation(request.On ? "Flat panel light on" : "Flat panel light off",
                (panel, ct) => panel.SetLightAsync(request.On, request.Brightness, ct), out var error), error));
        api.MapPost("/flatpanel/cover", (FlatPanelCoverRequest request, EquipmentService equipment) =>
            OperationResult(equipment.StartFlatPanelOperation(request.Closed ? "Closing the flat panel cover" : "Opening the flat panel cover",
                (panel, ct) => panel.SetCoverAsync(request.Closed, ct), out var error), error));
        // The power box: 12 V outputs, dew heaters, and which outputs must stay on. Answers once the box has done it.
        api.MapPost("/powerbox/output", (PowerOutputRequest r, PowerBoxService power) => PowerBoxCall(() => power.SetOutputAsync(r.Id, r.On)));
        api.MapPost("/powerbox/dew", (DewHeaterRequest r, PowerBoxService power) => PowerBoxCall(() => power.SetDewAsync(r.Id, r.On, r.Level, r.Auto)));
        api.MapPost("/powerbox/keep", (PowerKeepRequest r, PowerBoxService power) => PowerBoxCall(() =>
        {
            power.SetKeep(r.Id, r.Keep);
            return Task.CompletedTask;
        }));
        // The roof: opened and closed by hand here (a sequence does it itself). It never closes on an unparked mount.
        api.MapPost("/roof/open", (EquipmentService equipment, ObservatoryService observatory) =>
            OperationResult(equipment.StartRoofOperation("Opening the roof", (_, ct) => observatory.OpenRoofAsync(ct), out var error), error));
        api.MapPost("/roof/close", (EquipmentService equipment, ObservatoryService observatory) =>
            observatory.Roof is not null && observatory.CloseBlocked() is { } blocked
                ? Results.Problem(blocked, statusCode: StatusCodes.Status409Conflict)
                : OperationResult(equipment.StartRoofOperation("Closing the roof", (_, ct) => observatory.CloseRoofAsync(ct), out var error), error));
        api.MapPost("/roof/abort", async (EquipmentService equipment, CancellationToken ct) =>
        {
            await equipment.AbortRoofAsync(ct);
            return Results.NoContent();
        });
        api.MapPost("/simulator/weather", (SimulatedWeatherRequest request, EquipmentService equipment) =>
        {
            if (equipment.Weather is not Nova.Core.Simulation.ISimulatedWeather weather)
                return Results.Problem("The simulated weather station isn't in use", statusCode: StatusCodes.Status409Conflict);
            weather.Safety = request.Safety;
            return Results.NoContent();
        });
        api.MapPost("/rotator/move", (RotatorMoveRequest request, EquipmentService equipment) =>
            OperationResult(equipment.StartRotatorOperation($"Rotator to {request.Angle:0.##}°",
                (rotator, ct) => rotator.MoveToAsync(request.Angle, ct), out var error), error));
        api.MapPost("/rotator/halt", async (EquipmentService equipment, CancellationToken ct) =>
        {
            await equipment.HaltRotatorAsync(ct);
            return Results.NoContent();
        });

        // Guider (PHD2)
        api.MapPost("/guider/connect", async (GuiderService guider, ActivityLog log, CancellationToken ct) =>
        {
            try
            {
                await guider.ConnectAsync(ct);
                return Results.NoContent();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.Error("Could not connect to PHD2 (is it running with Tools ▸ Enable Server on?)", ex);
                return Results.Problem($"Could not connect to PHD2: {ex.Message}", statusCode: StatusCodes.Status502BadGateway);
            }
        });
        api.MapPost("/guider/disconnect", async (GuiderService guider) =>
        {
            await guider.DisconnectAsync();
            return Results.NoContent();
        });
        api.MapPost("/guider/guide", (GuideRequest request, GuiderService guider) =>
            OperationResult(guider.StartGuiding(new SettleSettings(request.SettlePixels, request.SettleSeconds, request.SettleTimeout),
                request.Recalibrate, out var error), error));
        api.MapPost("/guider/dither", (DitherRequest request, GuiderService guider) =>
            OperationResult(guider.Dither(request.Pixels, request.RaOnly,
                new SettleSettings(request.SettlePixels, request.SettleSeconds, request.SettleTimeout), out var error), error));
        api.MapPost("/guider/profile", (GuiderProfileRequest request, GuiderService guider, CancellationToken ct) =>
            ConflictOnRefusal(() => guider.SelectProfileAsync(request.Id, ct)));
        api.MapPost("/guider/equipment", (GuiderEquipmentRequest request, GuiderService guider, CancellationToken ct) =>
            ConflictOnRefusal(() => guider.SetEquipmentConnectedAsync(request.Connected, ct)));
        api.MapPost("/guider/stop", async (GuiderService guider, CancellationToken ct) =>
        {
            await guider.StopAsync(ct);
            return Results.NoContent();
        });

        // Guider: PHD2 or NOVA's own
        api.MapPost("/guider/backend", (GuiderBackendRequest request, GuiderService guider, CancellationToken ct) =>
            ConflictOnRefusal(() => guider.SetBackendAsync(request.Backend, ct)));
        api.MapPost("/guider/nova/settings", (NovaGuiderSettings settings, GuiderService guider) =>
        {
            if (guider.Nova is not { } nova) return Results.NotFound();
            try
            {
                nova.UpdateSettings(settings);
                return Results.NoContent();
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });
        api.MapPost("/guider/loop", (GuiderService guider) => OperationResult(guider.Loop(out var error), error));
        api.MapPost("/guider/calibrate", (GuiderService guider) => OperationResult(guider.Calibrate(out var error), error));
        api.MapPost("/guider/calibration/clear", (GuiderService guider) =>
        {
            guider.Nova?.ClearCalibration();
            return Results.NoContent();
        });
        api.MapPost("/guider/darks/build", (GuideDarksRequest request, GuiderService guider) =>
            OperationResult(guider.BuildDarks(request.Exposures, request.Frames, out var error), error));
        api.MapPost("/guider/darks/clear", (GuiderService guider) =>
        {
            guider.Nova?.ClearDarks();
            return Results.NoContent();
        });
        api.MapPost("/guider/select", (GuideStarRequest request, GuiderService guider) =>
            ConflictOnRefusal(() =>
            {
                (guider.Nova ?? throw new InvalidOperationException("NOVA's own guider isn't available")).SelectStar(request.X, request.Y);
                return Task.CompletedTask;
            }));
        // NOVA's guider: profiles (the user's own, and built-in presets)
        api.MapPost("/guider/nova/profiles/save", (GuideProfileRequest request, GuiderService guider) => ProfileCall(guider, n => n.SaveProfile(request.Name)));
        api.MapPost("/guider/nova/profiles/load", (GuideProfileRequest request, GuiderService guider) => ProfileCall(guider, n => n.LoadProfile(request.Name)));
        api.MapPost("/guider/nova/profiles/delete", (GuideProfileRequest request, GuiderService guider) => ProfileCall(guider, n => n.DeleteProfile(request.Name)));
        api.MapPost("/guider/assistant", (GuidingAssistantRequest request, GuiderService guider) =>
            OperationResult(guider.Assistant(request.Seconds, out var error), error));
        api.MapPost("/guider/assistant/apply", (GuiderService guider) =>
            ConflictOnRefusal(() =>
            {
                (guider.Nova ?? throw new InvalidOperationException("NOVA's own guider isn't available")).ApplyAssistant();
                return Task.CompletedTask;
            }));
        api.MapGet("/guider/logs", (GuiderService guider) => guider.Nova?.GuideLogs() ?? []);
        api.MapGet("/guider/logs/{name}", (string name, bool? drive, GuiderService guider) =>
            guider.Nova?.GuideLogPath(name, drive ?? false) is { } path
                ? Results.File(File.OpenRead(path), "text/plain", name)
                : Results.NotFound());
        api.MapGet("/guider/frame.png", (string? stretch, GuiderService guider) =>
            guider.Nova?.FramePng(stretch) is { } png ? Results.File(png, "image/png") : Results.NotFound());
    }

    /// <summary>
    /// Why the user can't move the mount right now (an exposure or a sequence would be spoiled), or null.
    /// Stop, park and abort stay allowed.
    /// </summary>
    public static string? ManualMoveLock(ImagingService imaging, SequencerService sequencer) =>
        sequencer.Running ? "The mount is locked while a sequence is running (paused too): stop the sequence first (Stop and Park still work)"
        : imaging.IsBusy ? "The mount is locked while the camera is exposing: wait for the image or abort it first (Stop and Park still work)"
        : null;

    private static bool TryParseTarget(SlewRequest request, out EquatorialCoordinates target, out IResult problem)
    {
        try
        {
            target = EquatorialCoordinates.Parse(request.Ra, request.Dec);
            problem = Results.Empty;
            return true;
        }
        catch (FormatException ex)
        {
            target = default;
            problem = Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            return false;
        }
    }

    private static void SendLevels(HttpResponse response, IReadOnlyList<ChannelLevel>? levels)
    {
        if (levels is not null)
            response.Headers["X-Nova-Levels"] = string.Join(';', levels.Select(l => FormattableString.Invariant($"{l.Sky:R},{l.Noise:R}")));
    }

    private static async Task<IResult> PowerBoxCall(Func<Task> action)
    {
        try
        {
            return await BadRequestOnArgument(action);
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or IOException)
        {
            return Results.Problem(ex.Message, statusCode: StatusCodes.Status409Conflict);
        }
    }

    private static async Task<IResult> BadRequestOnArgument(Func<Task> action)
    {
        try
        {
            await action();
            return Results.NoContent();
        }
        catch (ArgumentException ex)
        {
            return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>Runs a request, turning refusals (e.g. PHD2 "camera not found", "solve an image first") into a 409 with the message.</summary>
    private static IResult ProfileCall(GuiderService guider, Action<NovaGuider> call)
    {
        if (guider.Nova is not { } nova) return Results.NotFound();
        try
        {
            call(nova);
            return Results.NoContent();
        }
        catch (ArgumentException ex)
        {
            return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
        catch (InvalidOperationException ex)
        {
            return Results.Problem(ex.Message, statusCode: StatusCodes.Status409Conflict);
        }
    }

    private static async Task<IResult> ConflictOnRefusal(Func<Task> call)
    {
        try
        {
            await call();
            return Results.NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return Results.Problem(ex.Message, statusCode: StatusCodes.Status409Conflict);
        }
    }

    private static IResult OperationResult(bool started, string? error) =>
        started ? Results.Accepted() : Results.Problem(error, statusCode: StatusCodes.Status409Conflict);

    private static string Describe(CameraSettingsUpdate u) => string.Join(", ", new[]
    {
        u.CoolerOn is { } on ? $"cooler {(on ? "on" : "off")}" : null,
        u.DewHeater is { } heat ? $"dew heater {(heat ? "on" : "off")}" : null,
        u.TargetTemperature is { } t ? $"target {t:0.#} °C" : null,
        u.Gain is { } g ? $"gain {g:0.##}" : null,
        u.Offset is { } o ? $"offset {o:0.##}" : null,
        u.Iso is { } iso ? $"ISO {iso.Trim()}" : null,
        u.Binning is { } b ? $"bin {b}×{b}" : null,
        u.FrameType is { } f ? $"{f.ToString().ToLowerInvariant()} frames" : null,
    }.Where(s => s is not null));

    private static IResult Run(Action action)
    {
        action();
        return Results.NoContent();
    }
}
