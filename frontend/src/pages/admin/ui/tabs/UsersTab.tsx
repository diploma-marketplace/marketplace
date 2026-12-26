import styles from './Tabs.module.css'
import {Badge, Button, ErrorState, Select, Table, type TableColumn, TableFooter, TextField} from "@/shared/ui";
import {useMemo, useState} from "react";
import {useDebouncedValue} from "@/shared/lib";
import {type AccountStatus, type AdminUser, type UserRole, type UsersQuery, useUsers} from "@/entities/users";
import {EditUserDrawer} from "@/features/admin-users/ui/EditUserDrawer.tsx";
import {DeactivateUserDialog} from "@/features/admin-users/ui/DeactivateUserDialog.tsx";

export function UsersTab() {
    const [search, setSearch] = useState("");
    const debouncedSearch = useDebouncedValue(search)
    const [role, setRole] = useState<UserRole | undefined>(undefined);
    const [status, setStatus] = useState<AccountStatus | undefined>(undefined);
    const [page, setPage] = useState(1);
    const [editingId, setEditingId] = useState<number | undefined>(undefined);
    const [deactivating, setDeactivating] = useState<boolean>(false)

    const dateFormat = new Intl.DateTimeFormat('en-US', {
        month: 'short',
        day: '2-digit',
        year: 'numeric',
    });

    const query: UsersQuery = {
        search: debouncedSearch,
        role: role,
        status: status,
        page: page,
        pageSize: 6,
    }

    const {isPending, data, isError, refetch} = useUsers(query);

    const editingUser = useMemo(
        () => (editingId === null ? null : data?.items.find((u) => u.id === editingId) ?? null),
        [data, editingId],
    );

    const handleSearch = (value: string) => {
        setSearch(value);
        setPage(1);
    };

    const handleRole = (value: string) => {
        setRole(value === "" ? undefined : (value as UserRole));
        setPage(1);
    }

    const handleStatus = (value: string) => {
        setStatus(value === "" ? undefined : value as AccountStatus);
        setPage(1);
    }

    const handleReset = () => {
        setSearch("");
        setRole(undefined);
        setStatus(undefined);
        setPage(1);
    };

    const columns: TableColumn<AdminUser>[] = [
        {
            key: "user",
            header: "User",
            cell: (row) => (
                <div className={styles.userCell}>
                    <div className={styles.userAvatar}>{/* <img> once avatars exist, initials until then */}</div>
                    <span className={styles.userName}>{row.fullName}</span>
                    <span className={styles.userEmail}>{row.email}</span>
                </div>
            ),
        },
        {
            key: "role",
            header: "Role",
            cell: (row) => (
                <Badge>{row.role}</Badge>
            )
        },
        {
            key: "verification",
            header: "Verification",
            cell: (row) => (
                <Badge>{row.verificationStatus}</Badge>
            )
        },
        {
            key: "status",
            header: "Status",
            align: "start",
            cell: (row) => (
                <Badge>{row.accountStatus}</Badge>
            )
        },
        {
            key: "listings",
            header: "Listings",
            cell:(row) => row.activeListingsCount
        },
        {
            key: "joined",
            header: "Joined",
            cell: (row) => dateFormat.format(new Date(row.createdAt))
        },
        {
            key: "actions",
            header: "Actions",
            cell: (row) => (
                <div>
                    <Button variant="ghost" onClick={() => setEditingId(row.id)}>Edit</Button>
                </div>
            )
        }
    ];

    return(
        <div className={styles.page}>
            <div className={styles.glance}>
                <div>
                    <h2 className={styles.title}>Users</h2>
                    <p className={styles.subtitle}>Manage access, roles, and status.</p>
                </div>
            </div>
            <div className={styles.sorting}>
                <div className={styles.search}>
                    <TextField
                        label="Search name or email"
                        id="search"
                        value={search}
                        onChange={(e) => handleSearch(e.target.value)}
                    />
                </div>
                <div className={styles.sortOption}>
                    <Select
                        label="Role"
                        id="Role"
                        placeholder="Role: All"
                        value={role ?? ""}
                        onChange={(e) => handleRole(e.target.value)}
                        options={[
                            { value: "User", label: "User" },
                            { value: "Company", label: "Company" },
                            { value: "Admin", label: "Admin" },
                            { value: "Guest", label: "Guest" },
                        ]}
                    />
                </div>
                <div className={styles.sortOption}>
                    <Select
                        label="Status"
                        id="status"
                        placeholder="Status: All"
                        value={status ?? ""}
                        onChange={(e) => handleStatus(e.target.value)}
                        options={[
                            { value: "PendingContactVerification", label: "Pending Verification" },
                            { value: "Active", label: "Active" },
                            { value: "TemporarilyBlocked", label: "Temporarily Blocked" },
                            { value: "PermanentlyBlocked", label: "Permanently Blocked" },
                            { value: "Deactivated", label: "Deactivated" },
                        ]}
                    />
                </div>
                <div className={styles.resetBtn}>
                    <Button variant="ghost" onClick={handleReset} className={styles.sortingBtn}>Reset</Button>
                </div>
            </div>
            <div className={styles.table}>
                {isError && <ErrorState message="Failed to load products." onRetry={() => refetch()} />}
                <Table
                    caption="Users"
                    columns={columns}
                    rows={data?.items ?? []}
                    getRowKey={(row) => row.id}
                    isLoading={isPending}
                    footer={
                        <TableFooter
                            page={page}
                            pageSize={6}
                            totalCount={data?.totalCount ?? 0}
                            onPageChange={setPage}
                        />
                    }
                />
            </div>
            <EditUserDrawer
                user={editingUser}
                onClose={() => setEditingId(undefined)}
                onDeactivate={() => setDeactivating(true)}
            />
            <DeactivateUserDialog user={editingUser} open={deactivating} onClose={() => setDeactivating(false)} onDeactivated={() => setEditingId(undefined)}/>
        </div>
    )
}