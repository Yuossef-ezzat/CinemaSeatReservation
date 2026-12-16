namespace CinemaSeatReservation.Application.Services.Interfaces

open CinemaSeatReservation.Domain.Entities

type ICustomerService =
    abstract member FindByEmail: email: string -> Customer option
    abstract member GetOrCreate: name: string -> email: string -> Result<Customer, string>
