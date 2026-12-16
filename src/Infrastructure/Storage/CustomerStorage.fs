namespace CinemaSeatReservation.Infrastructure.Storage

open CinemaSeatReservation.Application.Services.Interfaces
open CinemaSeatReservation.Domain.Entities

type FileCustomerService(path: string) =
    interface ICustomerService with
        member _.FindByEmail email = CsvCustomerStorage.findByEmail path email
        member _.GetOrCreate name email = CsvCustomerStorage.getOrCreate path name email
