namespace Types

/// The current state of a seat in a showtime's cinema grid.
type SeatStatus =
    | Available
    | Reserved

/// A two-dimensional seat grid. Row and column indexes are zero-based.
type SeatGrid = SeatStatus[,]
