import { useEffect, useState } from "react";
import axios from "axios";

interface Shipment {
  id: string;
  orderId: string;
  customerName: string;
  shippingAddress: string;
  trackingNumber: string;
  status: string;
  createdAt: string;
}

function Shipments() {
  const [shipments, setShipments] = useState<Shipment[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [actionLoading, setActionLoading] = useState("");

  const fetchShipments = async () => {
    try {
      setLoading(true);
      setError("");

      const response = await axios.get(
        "https://localhost:7232/api/Shipment"
      );

      setShipments(response.data);
    } catch (err: unknown) {
      console.error("Shipment API Error:", err);

      if (axios.isAxiosError(err)) {
        setError(
          err.response
            ? `API Error ${err.response.status}: ${JSON.stringify(err.response.data)}`
            : err.message
        );
      } else {
        setError("Unable to load shipments.");
      }
    } finally {
      setLoading(false);
    }
  };

  const updateShipment = async (
    id: string,
    action: "dispatch" | "deliver"
  ) => {
    try {
      setActionLoading(id);

      await axios.put(
        `https://localhost:7232/api/Shipment/${id}/${action}`
      );

      await fetchShipments();
    } catch (err: unknown) {
      console.error("Shipment Update Error:", err);

      if (axios.isAxiosError(err)) {
        setError(
          err.response
            ? `API Error ${err.response.status}: ${JSON.stringify(err.response.data)}`
            : err.message
        );
      } else {
        setError("Unable to update shipment.");
      }
    } finally {
      setActionLoading("");
    }
  };

  useEffect(() => {
    fetchShipments();
  }, []);

  return (
    <div className="card">
      <div className="card-header d-flex justify-content-between align-items-center">
        <h5 className="mb-0">Shipment Management</h5>

        <button
          className="btn btn-primary btn-sm"
          onClick={fetchShipments}
          disabled={loading}
        >
          {loading ? "Loading..." : "Refresh"}
        </button>
      </div>

      <div className="card-body">
        {error && (
          <div className="alert alert-danger">{error}</div>
        )}

        {loading && <p>Loading shipments...</p>}

        {!loading && !error && shipments.length === 0 && (
          <div className="alert alert-info">
            No shipments found.
          </div>
        )}

        {!loading && shipments.length > 0 && (
          <div className="table-responsive">
            <table className="table table-bordered table-striped align-middle">
              <thead className="table-light">
                <tr>
                  <th>Shipment ID</th>
                  <th>Order ID</th>
                  <th>Customer</th>
                  <th>Tracking Number</th>
                  <th>Address</th>
                  <th>Status</th>
                  <th>Action</th>
                </tr>
              </thead>

              <tbody>
                {shipments.map((shipment) => (
                  <tr key={shipment.id}>
                    <td>{shipment.id}</td>
                    <td>{shipment.orderId}</td>
                    <td>{shipment.customerName}</td>
                    <td>{shipment.trackingNumber}</td>
                    <td>{shipment.shippingAddress}</td>

                    <td>
                      <span
                        className={`badge ${
                          shipment.status === "Delivered"
                            ? "bg-success"
                            : shipment.status === "Dispatched"
                            ? "bg-primary"
                            : "bg-warning text-dark"
                        }`}
                      >
                        {shipment.status}
                      </span>
                    </td>

                    <td>
                      {shipment.status === "Created" && (
                        <button
                          className="btn btn-sm btn-primary"
                          disabled={actionLoading === shipment.id}
                          onClick={() =>
                            updateShipment(shipment.id, "dispatch")
                          }
                        >
                          {actionLoading === shipment.id
                            ? "Updating..."
                            : "Dispatch"}
                        </button>
                      )}

                      {shipment.status === "Dispatched" && (
                        <button
                          className="btn btn-sm btn-success"
                          disabled={actionLoading === shipment.id}
                          onClick={() =>
                            updateShipment(shipment.id, "deliver")
                          }
                        >
                          {actionLoading === shipment.id
                            ? "Updating..."
                            : "Deliver"}
                        </button>
                      )}

                      {shipment.status === "Delivered" && (
                        <span className="text-success">
                          Completed
                        </span>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </div>
  );
}

export default Shipments;