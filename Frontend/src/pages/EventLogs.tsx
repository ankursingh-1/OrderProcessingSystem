import { useEffect, useState } from "react";
import axios from "axios";

interface EventLog {
  id: string;
  eventType: string;
  payload: string;
  status: string;
  attempts: number;
  createdAt: string;
  processedAt: string | null;
  nextAttemptAt: string | null;
  errorMessage: string | null;
}

function EventLogs() {
  const [events, setEvents] = useState<EventLog[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [selectedEvent, setSelectedEvent] = useState<EventLog | null>(null);

  const fetchEvents = async () => {
    try {
      setLoading(true);
      setError("");

      const response = await axios.get<EventLog[]>(
        "https://localhost:7221/api/Events"
      );

      setEvents(response.data);
    } catch (err: unknown) {
      console.error("Event Logs API Error:", err);

      if (axios.isAxiosError(err)) {
        setError(
          err.response
            ? `API Error ${err.response.status}: ${JSON.stringify(err.response.data)}`
            : err.message
        );
      } else {
        setError("Unable to load event logs.");
      }
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    fetchEvents();
  }, []);

  const getStatusClass = (status: string) => {
    switch (status?.toLowerCase()) {
      case "processed":
        return "bg-success";
      case "pending":
        return "bg-warning text-dark";
      case "processing":
        return "bg-primary";
      case "failed":
      case "deadletter":
        return "bg-danger";
      default:
        return "bg-secondary";
    }
  };

  const formatDate = (date: string | null) => {
    if (!date) return "-";
    return new Date(date).toLocaleString("en-IN");
  };

  const processedCount = events.filter(
    e => e.status?.toLowerCase() === "processed"
  ).length;

  const pendingCount = events.filter(
    e => e.status?.toLowerCase() === "pending"
  ).length;

  const failedCount = events.filter(
    e => ["failed", "deadletter"].includes(e.status?.toLowerCase())
  ).length;

  return (
    <div>
      <div className="d-flex justify-content-between align-items-center mb-4">
        <div>
          {/* <h4>Event Processing Logs</h4>
          <p className="text-muted mb-0">
            Monitor microservices event processing.
          </p> */}
        </div>

        <button
          className="btn btn-primary btn-sm"
          onClick={fetchEvents}
          disabled={loading}
        >
          {loading ? "Loading..." : "Refresh"}
        </button>
      </div>

      {error && (
        <div className="alert alert-danger">{error}</div>
      )}

      <div className="row mb-4">
        <div className="col-md-4 mb-3">
          <div className="card shadow-sm border-0 p-3">
            <h6 className="text-muted">Total Events</h6>
            <h3>{events.length}</h3>
          </div>
        </div>

        <div className="col-md-4 mb-3">
          <div className="card shadow-sm border-0 p-3">
            <h6 className="text-success">Processed Events</h6>
            <h3>{processedCount}</h3>
          </div>
        </div>

        <div className="col-md-4 mb-3">
          <div className="card shadow-sm border-0 p-3">
            <h6 className="text-danger">Failed Events</h6>
            <h3>{failedCount}</h3>
          </div>
        </div>

        <div className="col-md-3 mb-3">
  <div className="card shadow-sm border-0 p-3">
    <h6 className="text-warning">Pending Events</h6>
    <h3>{pendingCount}</h3>
  </div>
</div>
      </div>

      {loading && (
        <p className="text-muted">Loading event logs...</p>
      )}

      {!loading && !error && events.length === 0 && (
        <div className="alert alert-info">No events found.</div>
      )}

      {!loading && !error && events.length > 0 && (
        <div className="card shadow-sm">
          <div className="card-header">
            <h5 className="mb-0">All Events</h5>
          </div>

          <div className="card-body">
            <div className="table-responsive">
              <table className="table table-bordered table-hover align-middle">
                <thead className="table-light">
                  <tr>
                    <th>Event ID</th>
                    <th>Event Type</th>
                    <th>Status</th>
                    <th>Attempts</th>
                    <th>Created At</th>
                    <th>Processed At</th>
                    <th>Error Message</th>
                    <th>Details</th>
                  </tr>
                </thead>

                <tbody>
                  {events.map(event => (
                    <tr key={event.id}>
                      <td style={{ minWidth: "210px" }}>
                        <small>{event.id}</small>
                      </td>

                      <td>{event.eventType}</td>

                      <td>
                        <span className={`badge ${getStatusClass(event.status)}`}>
                          {event.status}
                        </span>
                      </td>

                      <td className="text-center">
                        {event.attempts}
                      </td>

                      <td style={{ minWidth: "150px" }}>
                        {formatDate(event.createdAt)}
                      </td>

                      <td style={{ minWidth: "150px" }}>
                        {formatDate(event.processedAt)}
                      </td>

                      <td style={{ minWidth: "200px" }}>
                        {event.errorMessage ? (
                          <span className="text-danger">
                            {event.errorMessage}
                          </span>
                        ) : (
                          <span className="text-muted">-</span>
                        )}
                      </td>

                      <td>
                        <button
                          className="btn btn-outline-primary btn-sm"
                          onClick={() => setSelectedEvent(event)}
                        >
                          View
                        </button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      )}

      {selectedEvent && (
        <div
          className="modal d-block"
          style={{ backgroundColor: "rgba(0,0,0,0.5)" }}
          onClick={() => setSelectedEvent(null)}
        >
          <div
            className="modal-dialog modal-lg modal-dialog-centered"
            onClick={e => e.stopPropagation()}
          >
            <div className="modal-content">
              <div className="modal-header">
                <h5 className="modal-title">Event Details</h5>
                <button
                  className="btn-close"
                  onClick={() => setSelectedEvent(null)}
                />
              </div>

              <div className="modal-body">
                <p><strong>Event ID:</strong> {selectedEvent.id}</p>
                <p><strong>Event Type:</strong> {selectedEvent.eventType}</p>
                <p><strong>Status:</strong> {selectedEvent.status}</p>
                <p><strong>Attempts:</strong> {selectedEvent.attempts}</p>
                <p><strong>Next Attempt:</strong> {formatDate(selectedEvent.nextAttemptAt)}</p>
                <p><strong>Error:</strong> {selectedEvent.errorMessage || "No error"}</p>

                <strong>Payload:</strong>
                <pre className="bg-light border rounded p-3 mt-2">
                  {(() => {
                    try {
                      return JSON.stringify(JSON.parse(selectedEvent.payload), null, 2);
                    } catch {
                      return selectedEvent.payload;
                    }
                  })()}
                </pre>
              </div>

              <div className="modal-footer">
                <button
                  className="btn btn-secondary"
                  onClick={() => setSelectedEvent(null)}
                >
                  Close
                </button>
              </div>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}

export default EventLogs;