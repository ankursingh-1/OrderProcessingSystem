import { useEffect, useState } from "react";
import axios from "axios";

interface Product {
  id: string;
  productId: string;
  productName: string;
  availableQuantity: number;
  reservedQuantity: number;
  updatedAt?: string;
}

function Inventory() {
  const [products, setProducts] = useState<Product[]>([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");

  const fetchInventory = async () => {
    try {
      setLoading(true);
      setError("");

      const response = await axios.get(
        "https://localhost:7060/api/Inventory/products"
      );

      setProducts(response.data);
    } catch (err) {
      console.error("Inventory API Error:", err);
      setError("Unable to load inventory. Check InventoryService.");
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    fetchInventory();
  }, []);

  return (
    <div className="card">
      <div className="card-header d-flex justify-content-between align-items-center">
        <h5 className="mb-0">Inventory Management</h5>

        <button
          className="btn btn-primary btn-sm"
          onClick={fetchInventory}
          disabled={loading}
        >
          {loading ? "Loading..." : "Refresh"}
        </button>
      </div>

      <div className="card-body">
        {error && (
          <div className="alert alert-danger">{error}</div>
        )}

        {loading && <p>Loading inventory...</p>}

        {!loading && !error && products.length === 0 && (
          <div className="alert alert-info">
            No inventory products found.
          </div>
        )}

        {!loading && products.length > 0 && (
          <div className="table-responsive">
            <table className="table table-bordered table-striped align-middle">
              <thead className="table-light">
                <tr>
                  <th>Product ID</th>
                  <th>Product Name</th>
                  <th>Available Stock</th>
                  <th>Reserved Stock</th>
                  <th>Total Stock</th>
                </tr>
              </thead>

              <tbody>
                {products.map((product) => (
                  <tr key={product.id || product.productId}>
                    <td>{product.productId}</td>
                    <td>{product.productName}</td>
                    <td>
                      <span className="badge bg-success">
                        {product.availableQuantity}
                      </span>
                    </td>
                    <td>
                      <span className="badge bg-warning text-dark">
                        {product.reservedQuantity}
                      </span>
                    </td>
                    <td>
                      {product.availableQuantity + product.reservedQuantity}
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

export default Inventory;