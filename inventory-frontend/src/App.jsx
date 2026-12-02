import { Suspense, lazy } from 'react';
import { BrowserRouter, Routes, Route, Navigate } from 'react-router-dom';
import { AuthProvider } from './context/AuthContext';
import { AssistantProvider } from './context/AssistantContext';
import { ThemeProvider } from './context/ThemeContext';
import ProtectedRoute from './components/common/ProtectedRoute';
import Layout from './components/layout/Layout';
import LoginPage from './pages/LoginPage';

const DashboardPage = lazy(() => import('./pages/DashboardPage'));
const WarehousesPage = lazy(() => import('./pages/WarehousesPage'));
const WarehouseDetailPage = lazy(() => import('./pages/WarehouseDetailPage'));
const ProductsPage = lazy(() => import('./pages/ProductsPage'));
const StockMovementsPage = lazy(() => import('./pages/StockMovementsPage'));
const SuppliersPage = lazy(() => import('./pages/SuppliersPage'));
const SupplierDetailPage = lazy(() => import('./pages/SupplierDetailPage'));
const CustomersPage = lazy(() => import('./pages/CustomersPage'));
const SupplierProductsPage = lazy(() => import('./pages/SupplierProductsPage'));
const PurchaseOrdersPage = lazy(() => import('./pages/PurchaseOrdersPage'));
const SalesOrdersPage = lazy(() => import('./pages/SalesOrdersPage'));
const StockCountsPage = lazy(() => import('./pages/StockCountsPage'));
const ReplenishmentPage = lazy(() => import('./pages/ReplenishmentPage'));
const AuditLogsPage = lazy(() => import('./pages/AuditLogsPage'));
const AssistantPage = lazy(() => import('./pages/AssistantPage'));
const DemandForecastingPage = lazy(() => import('./pages/DemandForecastingPage'));
const ProfilePage = lazy(() => import('./pages/ProfilePage'));
const UsersPage = lazy(() => import('./pages/UsersPage'));

const PageLoader = () => (
    <div className="flex min-h-[40vh] items-center justify-center">
        <div className="h-8 w-8 animate-spin rounded-full border-4 border-indigo-200 border-t-indigo-600" aria-label="Loading page" />
    </div>
);

function App() {
    return (
        <ThemeProvider>
            <AuthProvider>
                <AssistantProvider>
                <BrowserRouter>
                    <Suspense fallback={<PageLoader />}>
                    <Routes>
                    {/* Public Login Route */}
                    <Route path="/login" element={<LoginPage />} />

                    {/* Protected Application Routes */}
                    <Route
                        path="/profile"
                        element={
                            <ProtectedRoute>
                                <Layout>
                                    <ProfilePage />
                                </Layout>
                            </ProtectedRoute>
                        }
                    />
                    <Route
                        path="/"
                        element={
                            <ProtectedRoute>
                                <Layout>
                                    <DashboardPage />
                                </Layout>
                            </ProtectedRoute>
                        }
                    />
                    <Route
                        path="/warehouses"
                        element={
                            <ProtectedRoute>
                                <Layout>
                                    <WarehousesPage />
                                </Layout>
                            </ProtectedRoute>
                        }
                    />
                    <Route
                        path="/warehouses/:id"
                        element={
                            <ProtectedRoute>
                                <Layout>
                                    <WarehouseDetailPage />
                                </Layout>
                            </ProtectedRoute>
                        }
                    />
                    <Route
                        path="/products"
                        element={
                            <ProtectedRoute>
                                <Layout>
                                    <ProductsPage />
                                </Layout>
                            </ProtectedRoute>
                        }
                    />
                    <Route
                        path="/stock-movements"
                        element={
                            <ProtectedRoute>
                                <Layout>
                                    <StockMovementsPage />
                                </Layout>
                            </ProtectedRoute>
                        }
                    />
                    <Route
                        path="/suppliers"
                        element={
                            <ProtectedRoute>
                                <Layout>
                                    <SuppliersPage />
                                </Layout>
                            </ProtectedRoute>
                        }
                    />
                    <Route
                        path="/suppliers/:id"
                        element={
                            <ProtectedRoute>
                                <Layout>
                                    <SupplierDetailPage />
                                </Layout>
                            </ProtectedRoute>
                        }
                    />
                    <Route
                        path="/customers"
                        element={
                            <ProtectedRoute>
                                <Layout>
                                    <CustomersPage />
                                </Layout>
                            </ProtectedRoute>
                        }
                    />
                    <Route
                        path="/supplier-products"
                        element={
                            <ProtectedRoute>
                                <Layout>
                                    <SupplierProductsPage />
                                </Layout>
                            </ProtectedRoute>
                        }
                    />
                    <Route
                        path="/purchase-orders"
                        element={
                            <ProtectedRoute>
                                <Layout>
                                    <PurchaseOrdersPage />
                                </Layout>
                            </ProtectedRoute>
                        }
                    />
                    <Route
                        path="/sales-orders"
                        element={
                            <ProtectedRoute>
                                <Layout>
                                    <SalesOrdersPage />
                                </Layout>
                            </ProtectedRoute>
                        }
                    />
                    <Route
                        path="/stock-counts"
                        element={
                            <ProtectedRoute>
                                <Layout>
                                    <StockCountsPage />
                                </Layout>
                            </ProtectedRoute>
                        }
                    />
                    <Route
                        path="/replenishment"
                        element={
                            <ProtectedRoute>
                                <Layout>
                                    <ReplenishmentPage />
                                </Layout>
                            </ProtectedRoute>
                        }
                    />
                    <Route
                        path="/audit-logs"
                        element={
                            <ProtectedRoute>
                                <Layout>
                                    <AuditLogsPage />
                                </Layout>
                            </ProtectedRoute>
                        }
                    />
                    <Route
                        path="/assistant"
                        element={
                            <ProtectedRoute>
                                <Layout>
                                    <AssistantPage />
                                </Layout>
                            </ProtectedRoute>
                        }
                    />

                    {/* Catch all fallback */}
                    <Route path="/forecasting" element={
                        <ProtectedRoute>
                            <Layout><DemandForecastingPage /></Layout>
                        </ProtectedRoute>
                    } />
                    <Route path="/users" element={
                        <ProtectedRoute>
                            <Layout><UsersPage /></Layout>
                        </ProtectedRoute>
                    } />
                    <Route path="*" element={<Navigate to="/" replace />} />
                </Routes>
                </Suspense>
            </BrowserRouter>
                </AssistantProvider>
        </AuthProvider>
    </ThemeProvider>
    );
}

export default App;
