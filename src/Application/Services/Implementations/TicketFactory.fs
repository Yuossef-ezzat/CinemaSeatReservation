module TicketFactory

open System
open Types

/// Generates a unique ticket ID formatted as TKT-YYYYMMDD-XXXXXX.
let rec generateTicketId (existingIds: Set<string>) : string =
    let datePart = DateTime.Now.ToString("yyyyMMdd")
    let randomPart = Guid.NewGuid().ToString("N").Substring(0, 6).ToUpperInvariant()
    let candidate = $"TKT-{datePart}-{randomPart}"
    if Set.contains candidate existingIds then
        generateTicketId existingIds
    else
        candidate

/// Builds a Ticket record with a newly generated unique ID and current timestamp.
let createTicket
    (existingIds: Set<string>)
    (showtime: string)
    (row: int)
    (col: int)
    (customerName: string)
    : Ticket =
    { TicketId = generateTicketId existingIds
      BookingId = ""
      ShowtimeId = ""
      Showtime = showtime
      Row = row
      Col = col
      CustomerName = customerName.Trim()
      BookedAt = DateTime.Now }

let createTicketForBooking
    (bookingId: string)
    (existingIds: Set<string>)
    (showtime: string)
    (row: int)
    (col: int)
    (customerName: string)
    : Ticket =
    { createTicket existingIds showtime row col customerName with BookingId = bookingId }

/// Formats a Ticket as a multi-line human-readable receipt.
let formatTicket (ticket: Ticket) : string =
    let seat = SeatLayout.seatLabel ticket.Row ticket.Col
    let bookedAt = ticket.BookedAt.ToString("yyyy-MM-dd HH:mm:ss")

    String.Join(
        Environment.NewLine,
        [ "========================================"
          "        CINEMA TICKET RECEIPT"
          "========================================"
          $"Ticket ID : {ticket.TicketId}"
          (if String.IsNullOrWhiteSpace ticket.BookingId then "" else $"Booking ID: {ticket.BookingId}")
          $"Customer  : {ticket.CustomerName}"
          $"Showtime  : {ticket.Showtime}"
          $"Seat      : {seat} (Row {ticket.Row + 1}, Col {ticket.Col + 1})"
          $"Booked At : {bookedAt}"
          "========================================" ]
    )
