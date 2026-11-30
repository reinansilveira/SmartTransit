using SmartTransit.Application.Abstractions;
using SmartTransit.Application.Common;
using SmartTransit.Domain.Vehicles;

namespace SmartTransit.Application.Vehicles;

public sealed class VehicleService(
    IVehicleRepository vehicles,
    ILineRepository lines,
    IVehicleDirectory directory,
    IUnitOfWork unitOfWork)
{
    public async Task<VehicleResponse> GetAsync(long id, CancellationToken ct = default) =>
        VehicleResponse.From(await FindAsync(id, ct));

    public async Task<PagedResult<VehicleResponse>> ListAsync(long? lineId, PageRequest page, CancellationToken ct = default)
    {
        var (items, total) = await vehicles.ListAsync(lineId, page, ct);
        return new PagedResult<VehicleResponse>(items.Select(VehicleResponse.From).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<VehicleResponse> CreateAsync(VehicleRequest request, CancellationToken ct = default)
    {
        var vehicle = new Vehicle(request.Prefix, request.Model, request.LineId);
        await EnsureValidAsync(vehicle, null, ct);

        vehicles.Add(vehicle);
        await unitOfWork.SaveChangesAsync(ct);
        return VehicleResponse.From(vehicle);
    }

    public async Task<VehicleResponse> UpdateAsync(long id, VehicleRequest request, CancellationToken ct = default)
    {
        var vehicle = await FindAsync(id, ct);
        vehicle.Update(request.Prefix, request.Model, request.LineId);
        await EnsureValidAsync(vehicle, id, ct);

        await unitOfWork.SaveChangesAsync(ct);
        directory.Invalidate(id);
        return VehicleResponse.From(vehicle);
    }

    public async Task DeleteAsync(long id, CancellationToken ct = default)
    {
        var vehicle = await FindAsync(id, ct);
        vehicles.Remove(vehicle);
        await unitOfWork.SaveChangesAsync(ct);
        directory.Invalidate(id);
    }

    private async Task EnsureValidAsync(Vehicle vehicle, long? exceptId, CancellationToken ct)
    {
        if (await vehicles.PrefixExistsAsync(vehicle.Prefix, exceptId, ct))
            throw new ConflictException($"Já existe um veículo com o prefixo {vehicle.Prefix}.");
        if (vehicle.LineId is { } lineId && !await lines.ExistsAsync(lineId, ct))
            throw new NotFoundException("Linha", lineId);
    }

    private async Task<Vehicle> FindAsync(long id, CancellationToken ct) =>
        await vehicles.GetByIdAsync(id, ct) ?? throw new NotFoundException("Veículo", id);
}
