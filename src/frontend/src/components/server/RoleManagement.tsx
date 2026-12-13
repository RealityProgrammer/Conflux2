import { useCommunityServerContext } from "../../contexts/CommunityServerContext.tsx";
import {
  type GetServerRolesByServerIdQuery,
  useInfiniteGetAssignableServerRolesQuery,
  useInfiniteGetServerRolesByServerIdQuery,
} from "../../graphql/infiniteQueries.ts";
import { type ReactNode, useEffect, useRef, useState } from "react";
import { BsCircleFill, BsPlusLg, BsTrashFill } from "react-icons/bs";
import VirtualizedScrollList from "../VirtualizedScrollList.tsx";
import DateTimeText from "../DateTimeText.tsx";
import PermissionStatesPill from "./PermissionStatesPill.tsx";
import { Accordion, Separator } from "radix-ui";
import IconButton from "../IconButton.tsx";
import { z } from "zod";
import { Controller, type SubmitHandler, useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { ServerPermission, SpecialRoleType } from "../../graphql/types.ts";
import { FaSave } from "react-icons/fa";
import { FaPencil, FaXmark } from "react-icons/fa6";
import ErrorPopover from "../ErrorPopover.tsx";
import { serverService } from "../../api/serverService.ts";
import Spinner from "../Spinner.tsx";
import { toast } from "react-toastify";
import type { ServerRoleDto } from "../../api/types.ts";
import { type InfiniteData, useQueryClient } from "@tanstack/react-query";
import { PermissionState } from "../../api/schema.ts";
import { useDebounceValue } from "usehooks-ts";
import useSignalREvent from "../../hooks/useSignalREvent.ts";
import type { ServerRoleCreatedEvent, ServerRoleDeletedEvent } from "../../api/events.ts";
import { useUnsavedChanges, useUnsavedChangesOnBlock } from "../../contexts/UnsavedChangesContext.tsx";
import { Avatar } from "../Avatar.tsx";
import AlertDialog from "../AlertActionDialog.tsx";

type RoleDisplayElement = NonNullable<
  NonNullable<GetServerRolesByServerIdQuery["communityServerRoles"]>["nodes"]
>[number];

export default function RoleManagement() {
  const {
    detailsQueryResult: { data: serverDetails },
  } = useCommunityServerContext();
  const serverId = serverDetails!.id;

  const { guard } = useUnsavedChanges();

  const queryClient = useQueryClient();
  const [isEditingRole, setIsEditingRole] = useState(false);

  const [roleName, setRoleName] = useDebounceValue("", 500);

  const { data, hasNextPage, isFetchingNextPage, fetchNextPage, isLoading } =
    useInfiniteGetServerRolesByServerIdQuery(
      {
        serverId,
        nameFilter: roleName,
        after: null,
      },
      {
        initialPageParam: { after: null },
        getNextPageParam: (lastPage: GetServerRolesByServerIdQuery): { after: string } | undefined => {
          const pageInfo = lastPage?.communityServerRoles?.pageInfo;

          if (pageInfo?.hasNextPage && pageInfo?.endCursor) {
            return { after: pageInfo.endCursor };
          }

          return undefined;
        },
        staleTime: 0,
      },
    );

  const invalidateRoleQuery = () => {
    queryClient.invalidateQueries({
      queryKey: useInfiniteGetServerRolesByServerIdQuery.getKey({
        serverId,
        after: null,
      }),
    });

    queryClient.invalidateQueries({
      queryKey: useInfiniteGetAssignableServerRolesQuery.getKey({ serverId }),
    });
  };

  const updateRoleData = (role: ServerRoleDto) => {
    queryClient.setQueryData<InfiniteData<GetServerRolesByServerIdQuery>>(
      useInfiniteGetServerRolesByServerIdQuery.getKey({
        serverId,
        nameFilter: roleName,
        after: null,
      }),
      (
        oldData: NoInfer<InfiniteData<GetServerRolesByServerIdQuery>> | undefined,
      ): NoInfer<InfiniteData<GetServerRolesByServerIdQuery>> | undefined => {
        if (!oldData) return oldData;

        return {
          ...oldData,
          pages: oldData.pages.map((page) => ({
            ...page,
            communityServerRoles: {
              ...page.communityServerRoles!,
              nodes: page.communityServerRoles?.nodes!.map((node) => {
                if (node.id !== role.id) {
                  return node;
                }

                return {
                  ...node,
                  name: role.name,
                  authorizeLevel: role.authorizeLevel,
                  permissions: Object.keys(role.permissions).map((key: string) => {
                    return {
                      permission: key as ServerPermission,
                      state: role.permissions[key as ServerPermission] ?? PermissionState.Inherit,
                    };
                  }),
                };
              }),
            },
          })),
        };
      },
    );
  };

  const deleteRoleData = (roleId: string) => {
    queryClient.setQueryData<InfiniteData<GetServerRolesByServerIdQuery>>(
      useInfiniteGetServerRolesByServerIdQuery.getKey({
        serverId,
        nameFilter: roleName,
        after: null,
      }),
      (
        oldData: NoInfer<InfiniteData<GetServerRolesByServerIdQuery>> | undefined,
      ): NoInfer<InfiniteData<GetServerRolesByServerIdQuery>> | undefined => {
        if (!oldData) return oldData;

        return {
          ...oldData,
          pages: oldData.pages.map((page) => ({
            ...page,
            communityServerRoles: {
              ...page.communityServerRoles!,
              nodes: page.communityServerRoles?.nodes!.filter((node) => node.id !== roleId),
            },
          })),
        };
      },
    );
  };

  const allRoles: RoleDisplayElement[] =
    data?.pages.flatMap(
      (page: GetServerRolesByServerIdQuery): RoleDisplayElement[] =>
        page?.communityServerRoles?.nodes ?? [],
    ) ?? [];

  const [selectedRoleId, setSelectedRoleId] = useState<string | undefined>();

  const selectedRole = allRoles.find((role) => role.id === selectedRoleId);

  const handleSelectRoleId = guard((role: RoleDisplayElement) => {
    setSelectedRoleId(role.id);
    setIsEditingRole(false);
  });

  useSignalREvent("ServerRoleDeleted", (event: ServerRoleDeletedEvent) => {
    if (serverId !== event.serverId) return;

    deleteRoleData(event.roleId);

    if (selectedRoleId === event.roleId) {
      setSelectedRoleId(undefined);
    }
  });

  return (
    <>
      <header className="mb-0 flex-none">
        <h3 className="text-xl font-bold text-white">Role Management</h3>
        <p className="text-sm text-gray-400">
          Where power trips are just a click away. Handle with care (or don't, we're not your mom).
        </p>
      </header>

      <div className="flex min-h-0 flex-1 gap-2 overflow-hidden">
        <section className="flex w-64 flex-col rounded-lg border-2 border-gray-600 bg-gray-700">
          <RoleList
            roles={allRoles}
            isLoading={isLoading}
            hasNextPage={hasNextPage}
            isFetchingNextPage={isFetchingNextPage}
            fetchNextPage={() => {
              fetchNextPage();
            }}
            invalidateRoleQuery={invalidateRoleQuery}
            setRoleName={setRoleName}
            selectedRoleId={selectedRoleId}
            setSelectedRole={handleSelectRoleId}
          />
        </section>

        <section
          className={`flex-1 space-y-2 overflow-y-auto rounded-lg border-2 border-gray-600 bg-gray-700 p-3 transition-colors`}
        >
          {selectedRoleId && selectedRole ? (
            <RoleDetails
              key={selectedRoleId}
              role={selectedRole}
              isEditingRole={isEditingRole}
              setIsEditingRole={setIsEditingRole}
              updateRoleData={updateRoleData}
              deleteRoleData={deleteRoleData}
            />
          ) : (
            <div className="flex h-full items-center justify-center text-gray-500 select-none">
              Select a role to view details
            </div>
          )}
        </section>
      </div>
    </>
  );
}

type RoleListProps = {
  roles: RoleDisplayElement[];
  isLoading: boolean;
  hasNextPage: boolean;
  isFetchingNextPage: boolean;
  fetchNextPage: () => void;
  invalidateRoleQuery: () => void;
  setRoleName: (value: string) => void;
  selectedRoleId?: string;
  setSelectedRole: (role: RoleDisplayElement) => void;
};

const createRoleSchema = z.object({
  name: z.string().min(1, { message: "Name cannot be empty." }).max(32, {
    message: "Name can only have maximum length of 32 characters.",
  }),
});

type CreateRoleFormValues = z.infer<typeof createRoleSchema>;

function RoleList({
  roles,
  isLoading,
  hasNextPage,
  isFetchingNextPage,
  fetchNextPage,
  invalidateRoleQuery,
  setRoleName,
  selectedRoleId,
  setSelectedRole,
}: RoleListProps) {
  const {
    detailsQueryResult: { data: serverDetails },
    hasPermission,
  } = useCommunityServerContext();
  const serverId = serverDetails!.id;

  const {
    reset,
    register,
    handleSubmit,
    watch,
    clearErrors,
    formState: { errors, isSubmitting },
  } = useForm<CreateRoleFormValues>({
    resolver: zodResolver(createRoleSchema),
    mode: "onSubmit",
    reValidateMode: "onSubmit",
    defaultValues: { name: "" },
  });

  const watchedName = watch("name");
  useEffect(() => {
    setRoleName(watchedName);
  }, [watchedName, setRoleName]);

  const idempotencyKeyRef = useRef<string | null>(null);

  // generate idempotency key everytime the name changed, it make sense to do so lmao
  useEffect(() => {
    if (watchedName.trim() !== "") {
      idempotencyKeyRef.current = crypto.randomUUID();
    } else {
      idempotencyKeyRef.current = null;
    }
  }, [watchedName]);

  const handleCreateRole: SubmitHandler<CreateRoleFormValues> = async (data: CreateRoleFormValues) => {
    if (!idempotencyKeyRef.current) {
      idempotencyKeyRef.current = crypto.randomUUID();
    }

    const response = await serverService.createRole(serverId, data.name, idempotencyKeyRef.current);

    if (response.success) {
      invalidateRoleQuery();
      idempotencyKeyRef.current = null;

      reset(data);
    } else {
      toast.error("Failed to create role.");
    }
  };

  useSignalREvent("ServerRoleCreated", (event: ServerRoleCreatedEvent) => {
    if (serverId !== event.serverId) return;

    invalidateRoleQuery();
  });

  return (
    <>
      <form
        onSubmit={handleSubmit(handleCreateRole)}
        className="flex flex-row items-center gap-1 overflow-x-hidden border-b-2 border-b-gray-600 p-2"
      >
        <ErrorPopover open={!!errors.name} content={errors.name?.message}>
          <input
            type="text"
            placeholder="New role name"
            className="input-field h-8 min-w-0 flex-1 text-sm"
            {...register("name")}
            onBlur={(e) => {
              register("name").onBlur(e);

              if (errors.name) {
                clearErrors("name");
              }
            }}
          />
        </ErrorPopover>

        {hasPermission(ServerPermission.CreateRole) && (
          <button
            type="submit"
            disabled={isSubmitting}
            className="button-theme-primary flex-none cursor-pointer rounded p-1.5"
          >
            {isSubmitting ? <Spinner className="size-4 fill-white" /> : <BsPlusLg className="size-4" />}
          </button>
        )}
      </form>

      <VirtualizedScrollList
        itemCount={roles.length}
        isLoading={isLoading}
        estimateSize={() => 36}
        keyExtractor={(index) => roles[index].id}
        hasNextPage={hasNextPage}
        isFetchingNextPage={isFetchingNextPage}
        fetchNextPage={() => {
          fetchNextPage();
        }}
        renderItem={(itemIndex) => {
          const role: RoleDisplayElement = roles[itemIndex];

          return (
            <button
              className={`hover-highlight flex w-full cursor-pointer flex-row items-center gap-2 px-2 text-left ${selectedRoleId === role.id ? "bg-white/8" : ""}`}
              onClick={() => setSelectedRole(role)}
            >
              <BsCircleFill className="size-2.5 flex-none fill-blue-500" />

              <span className="flex-1 truncate text-sm">{role.name}</span>

              {role.specialRoleType === SpecialRoleType.None && (
                <span className="flex-none truncate text-xs text-gray-500 align-middle">{role.numMembers}</span>
              )}
            </button>
          );
        }}
        hideVerticalScrollbar={true}
      />
    </>
  );
}

const updateRoleSchema = z.object({
  name: z
    .string()
    .min(1, { error: "Name cannot be empty." })
    .max(32, { error: "Name can only have maximum length of 32 characters." }),
  authorizeLevel: z
    .number({ error: "A valid integer number is required." })
    .int({ error: "A valid integer number is required." })
    .refine((val) => val === -1 || (val >= 1 && val <= 500000), {
      message: "Value must be a positive integer between 1 and 500000.",
    }),

  permissions: z.record(z.enum(ServerPermission), z.enum(PermissionState)),
});

type UpdateRoleFormValues = z.infer<typeof updateRoleSchema>;

type RoleDetailsProps = {
  role: RoleDisplayElement;
  isEditingRole: boolean;
  setIsEditingRole: (value: boolean) => void;
  updateRoleData: (value: ServerRoleDto) => void;
  deleteRoleData: (roleId: string) => void;
};

function RoleDetails({
  role,
  isEditingRole,
  setIsEditingRole,
  updateRoleData,
  deleteRoleData,
}: RoleDetailsProps) {
  const {
    detailsQueryResult: { data: serverDetails },
    hasPermission,
  } = useCommunityServerContext();
  const serverId = serverDetails!.id;

  const { setDirty } = useUnsavedChanges();

  const isEditable =
    serverDetails!.authorizeInfo.authorizeLevel >= role.authorizeLevel &&
    role.specialRoleType != SpecialRoleType.Owner;

  const formRef = useRef<HTMLFormElement | null>(null);
  const {
    register,
    handleSubmit,
    getValues,
    setError,
    reset,
    control,
    formState: { errors, isSubmitting, isDirty, dirtyFields },
  } = useForm<UpdateRoleFormValues>({
    resolver: zodResolver(updateRoleSchema),
    mode: "onSubmit",
    reValidateMode: "onSubmit",
    defaultValues: {
      name: role.name,
      authorizeLevel: role.authorizeLevel,
      permissions:
        role.specialRoleType === SpecialRoleType.Owner
          ? Object.values(ServerPermission).reduce((acc, curr) => {
              return { ...acc, [curr]: PermissionState.Enable };
            }, {})
          : Object.values(ServerPermission).reduce((acc, curr) => {
              return {
                ...acc,
                [curr]:
                  role.permissions.find((p) => p.permission === curr)?.state ?? PermissionState.Inherit,
              };
            }, {}),
    },
  });

  useEffect(() => {
    setDirty(isDirty);
  }, [isDirty, setDirty]);

  useEffect(() => () => setDirty(false), [setDirty]);

  useUnsavedChangesOnBlock(() => {
    const element = formRef.current;
    if (!element) return;

    element.classList.add("animate-horizontalShake");
    toast.warning("You have unsaved role changes.");
  });

  const handleUpdateRole: SubmitHandler<UpdateRoleFormValues> = async (data: UpdateRoleFormValues) => {
    if (!isEditable) return;

    let updatedPermissionStates: Record<ServerPermission, PermissionState> | undefined = undefined;
    if (dirtyFields.permissions) {
      updatedPermissionStates = {} as Record<ServerPermission, PermissionState>;

      for (const [key, isDirty] of Object.entries(dirtyFields.permissions)) {
        if (!isDirty) continue;

        updatedPermissionStates[key as ServerPermission] = data.permissions[key as ServerPermission];
      }
    }

    const response = await serverService.updateRole(serverId, role.id, {
      name: dirtyFields.name ? data.name : undefined,
      authorizeLevel: dirtyFields.authorizeLevel ? data.authorizeLevel : undefined,
      permissionStates: updatedPermissionStates ?? ({} as Record<ServerPermission, PermissionState>),
    });

    if (response.success && response.data) {
      updateRoleData(response.data);
      reset(data);
      setIsEditingRole(false);
    } else {
      setError("root", {
        message: response.error?.message ?? "Unknown error.",
      });
    }
  };

  const handleDeleteRole = async () => {
    const response = await serverService.deleteRole(serverId, role.id);

    if (response.success) {
      deleteRoleData(role.id);
    } else {
      toast.error("Failed to delete role.");
    }
  };

  return (
    <form
      ref={formRef}
      onSubmit={handleSubmit(handleUpdateRole)}
      onAnimationEnd={() => {
        formRef.current?.classList.remove("animate-horizontalShake");
      }}
    >
      <header className="mb-2 flex flex-row items-center justify-between">
        <div className="flex flex-row items-center gap-2">
          {isEditingRole && role.specialRoleType === SpecialRoleType.None ? (
            <input
              className="input-field h-7 w-48"
              defaultValue={getValues("name")}
              {...register("name")}
            />
          ) : (
            <h4 className="text-xl font-semibold text-white">{role.name}</h4>
          )}

          <span className="ml-1 rounded bg-gray-600 px-2 py-0.5 text-xs">{role.numMembers} members</span>
        </div>

        {hasPermission(ServerPermission.UpdateRole) && isEditable && (
          <>
            {isEditingRole ? (
              <div className="flex flex-row gap-2">
                <IconButton
                  type="button"
                  theme="danger"
                  onClick={() => {
                    setIsEditingRole(false);
                    reset();
                  }}
                  disabled={isSubmitting}
                >
                  <FaXmark className="size-5" />
                </IconButton>

                {isSubmitting ? (
                  <Spinner className="size-5 fill-white" />
                ) : (
                  <IconButton type="submit" theme="info">
                    <FaSave className="size-5" />
                  </IconButton>
                )}
              </div>
            ) : (
              <IconButton theme="info" onClick={() => setIsEditingRole(!isEditingRole)}>
                <FaPencil className="size-5" />
              </IconButton>
            )}
          </>
        )}
      </header>

      <section>
        <h4 className="group-label">General Information</h4>

        <ul className="flex flex-col rounded-lg border-2 border-gray-600 bg-gray-700 p-3 text-sm font-medium text-zinc-300 shadow-sm">
          <li className="flex items-center justify-between gap-2 px-2.5">
            <span>Created By</span>

            <div className="ring-gray-550 flex flex-row items-center gap-2 rounded-md px-3 py-1 ring">
              <Avatar.User
                userId={role.creatorUser!.id}
                version={role.creatorUser?.avatarVersion}
                className="size-5 flex-none overflow-hidden rounded-full"
              />

              <span className="flex-1 text-sm font-medium text-zinc-200">
                {role.creatorUser?.displayName ?? "Deleted User"}
              </span>

              <span className="ml-1 flex-1 border-l border-zinc-700 pl-2 text-xs text-zinc-500">
                <DateTimeText value={new Date(role.createdAt)} />
              </span>
            </div>
          </li>

          <Separator.Root className="horizontal-separator my-3" />

          <li className="flex items-center justify-between gap-2 px-2.5 py-1">
            <span>Special Role</span>

            <span className="text-sm font-medium text-zinc-300">{role.specialRoleType}</span>
          </li>

          <Separator.Root className="horizontal-separator my-3" />

          <li className="flex items-center justify-between gap-2 px-2.5 py-1">
            <span>Authorize Level</span>

            {isEditingRole && role.specialRoleType === SpecialRoleType.None ? (
              <ErrorPopover open={!!errors.authorizeLevel} content={errors.authorizeLevel?.message}>
                <input
                  type="text"
                  className="input-field h-[29.6px] w-64 text-sm"
                  placeholder="Enter Authorize Level"
                  {...register("authorizeLevel", {
                    setValueAs: (value) => (value === "" || value == null ? null : Number(value)),
                  })}
                />
              </ErrorPopover>
            ) : (
              <span className="font-mono">{role.authorizeLevel}</span>
            )}
          </li>
        </ul>
      </section>

      <section className="mt-2 space-y-1">
        <h4 className="group-label">Permissions</h4>

        <Accordion.Root type="multiple">
          <PermissionGroupAccordion header="Role">
            <ul className="grid grid-cols-1 gap-x-6 gap-y-2 p-2 sm:grid-cols-2 xl:grid-cols-3">
              <li className="flex flex-row items-center gap-2 text-sm">
                <span className="flex-1">Manage Role</span>

                <Controller
                  control={control}
                  name="permissions.ManageRoles"
                  render={({ field }) => (
                    <ErrorPopover
                      open={!!errors.permissions?.ManageRoles}
                      content={errors.permissions?.ManageRoles?.message}
                    >
                      <PermissionStatesPill
                        value={field.value}
                        onValueChange={field.onChange}
                        disabled={!isEditingRole}
                      />
                    </ErrorPopover>
                  )}
                />
              </li>

              <li className="flex flex-row items-center gap-2 text-sm">
                <span className="flex-1">Create Role</span>

                <Controller
                  control={control}
                  name="permissions.CreateRole"
                  render={({ field }) => (
                    <ErrorPopover
                      open={!!errors.permissions?.CreateRole}
                      content={errors.permissions?.CreateRole?.message}
                    >
                      <PermissionStatesPill
                        value={field.value}
                        onValueChange={field.onChange}
                        disabled={!isEditingRole}
                      />
                    </ErrorPopover>
                  )}
                />
              </li>

              <li className="flex flex-row items-center gap-2 text-sm">
                <span className="flex-1">Update Role</span>

                <Controller
                  control={control}
                  name="permissions.UpdateRole"
                  render={({ field }) => (
                    <ErrorPopover
                      open={!!errors.permissions?.UpdateRole}
                      content={errors.permissions?.UpdateRole?.message}
                    >
                      <PermissionStatesPill
                        value={field.value}
                        onValueChange={field.onChange}
                        disabled={!isEditingRole}
                      />
                    </ErrorPopover>
                  )}
                />
              </li>

              <li className="flex flex-row items-center gap-2 text-sm">
                <span className="flex-1">Delete Role</span>

                <Controller
                  control={control}
                  name="permissions.DeleteRole"
                  render={({ field }) => (
                    <ErrorPopover
                      open={!!errors.permissions?.DeleteRole}
                      content={errors.permissions?.DeleteRole?.message}
                    >
                      <PermissionStatesPill
                        value={field.value}
                        onValueChange={field.onChange}
                        disabled={!isEditingRole}
                      />
                    </ErrorPopover>
                  )}
                />
              </li>
            </ul>
          </PermissionGroupAccordion>

          <PermissionGroupAccordion header="Channel">
            <ul className="grid grid-cols-1 gap-x-6 gap-y-2 p-2 sm:grid-cols-2 xl:grid-cols-3">
              <li className="flex flex-row items-center gap-2 text-sm">
                <span className="flex-1">Create Channel</span>

                <Controller
                  control={control}
                  name="permissions.CreateChannel"
                  render={({ field }) => (
                    <ErrorPopover
                      open={!!errors.permissions?.CreateChannel}
                      content={errors.permissions?.CreateChannel?.message}
                    >
                      <PermissionStatesPill
                        value={field.value}
                        onValueChange={field.onChange}
                        disabled={!isEditingRole}
                      />
                    </ErrorPopover>
                  )}
                />
              </li>

              <li className="flex flex-row items-center gap-2 text-sm">
                <span className="flex-1">Delete Channel</span>

                <Controller
                  control={control}
                  name="permissions.DeleteChannel"
                  render={({ field }) => (
                    <ErrorPopover
                      open={!!errors.permissions?.DeleteChannel}
                      content={errors.permissions?.DeleteChannel?.message}
                    >
                      <PermissionStatesPill
                        value={field.value}
                        onValueChange={field.onChange}
                        disabled={!isEditingRole}
                      />
                    </ErrorPopover>
                  )}
                />
              </li>
            </ul>
          </PermissionGroupAccordion>

          <PermissionGroupAccordion header="Conversation">
            <ul className="grid grid-cols-1 gap-x-6 gap-y-2 p-2 sm:grid-cols-2 xl:grid-cols-3">
              <li className="flex flex-row items-center gap-2 text-sm">
                <span className="flex-1">Read Messages</span>

                <Controller
                  control={control}
                  name="permissions.ReadMessage"
                  render={({ field }) => (
                    <ErrorPopover
                      open={!!errors.permissions?.ReadMessage}
                      content={errors.permissions?.ReadMessage?.message}
                    >
                      <PermissionStatesPill
                        value={field.value}
                        onValueChange={field.onChange}
                        disabled={!isEditingRole}
                      />
                    </ErrorPopover>
                  )}
                />
              </li>

              <li className="flex flex-row items-center gap-2 text-sm">
                <span className="flex-1">Send Messages</span>

                <Controller
                  control={control}
                  name="permissions.SendMessage"
                  render={({ field }) => (
                    <ErrorPopover
                      open={!!errors.permissions?.SendMessage}
                      content={errors.permissions?.SendMessage?.message}
                    >
                      <PermissionStatesPill
                        value={field.value}
                        onValueChange={field.onChange}
                        disabled={!isEditingRole}
                      />
                    </ErrorPopover>
                  )}
                />
              </li>

              <li className="flex flex-row items-center gap-2 text-sm">
                <span className="flex-1">Edit Messages</span>

                <Controller
                  control={control}
                  name="permissions.EditMessage"
                  render={({ field }) => (
                    <ErrorPopover
                      open={!!errors.permissions?.EditMessage}
                      content={errors.permissions?.EditMessage?.message}
                    >
                      <PermissionStatesPill
                        value={field.value}
                        onValueChange={field.onChange}
                        disabled={!isEditingRole}
                      />
                    </ErrorPopover>
                  )}
                />
              </li>

              <li className="flex flex-row items-center gap-2 text-sm">
                <span className="flex-1">Delete Messages</span>

                <Controller
                  control={control}
                  name="permissions.DeleteMessage"
                  render={({ field }) => (
                    <ErrorPopover
                      open={!!errors.permissions?.DeleteMessage}
                      content={errors.permissions?.DeleteMessage?.message}
                    >
                      <PermissionStatesPill
                        value={field.value}
                        onValueChange={field.onChange}
                        disabled={!isEditingRole}
                      />
                    </ErrorPopover>
                  )}
                />
              </li>

              <li className="flex flex-row items-center gap-2 text-sm">
                <span className="flex-1">Pin Messages</span>

                <Controller
                  control={control}
                  name="permissions.PinMessage"
                  render={({ field }) => (
                    <ErrorPopover
                      open={!!errors.permissions?.PinMessage}
                      content={errors.permissions?.PinMessage?.message}
                    >
                      <PermissionStatesPill
                        value={field.value}
                        onValueChange={field.onChange}
                        disabled={!isEditingRole}
                      />
                    </ErrorPopover>
                  )}
                />
              </li>

              <li className="flex flex-row items-center gap-2 text-sm">
                <span className="flex-1">Unpin Messages</span>

                <Controller
                  control={control}
                  name="permissions.UnpinMessage"
                  render={({ field }) => (
                    <ErrorPopover
                      open={!!errors.permissions?.UnpinMessage}
                      content={errors.permissions?.UnpinMessage?.message}
                    >
                      <PermissionStatesPill
                        value={field.value}
                        onValueChange={field.onChange}
                        disabled={!isEditingRole}
                      />
                    </ErrorPopover>
                  )}
                />
              </li>
            </ul>
          </PermissionGroupAccordion>

          <PermissionGroupAccordion header="Member">
            <ul className="grid grid-cols-1 gap-x-6 gap-y-2 p-2 sm:grid-cols-2 xl:grid-cols-3">
              <li className="flex flex-row items-center gap-2 text-sm">
                <span className="flex-1">Manage Members</span>

                <Controller
                  control={control}
                  name="permissions.ManageMembers"
                  render={({ field }) => (
                    <ErrorPopover
                      open={!!errors.permissions?.ManageMembers}
                      content={errors.permissions?.ManageMembers?.message}
                    >
                      <PermissionStatesPill
                        value={field.value}
                        onValueChange={field.onChange}
                        disabled={!isEditingRole}
                      />
                    </ErrorPopover>
                  )}
                />
              </li>

              <li className="flex flex-row items-center gap-2 text-sm">
                <span className="flex-1">Update Roles</span>

                <Controller
                  control={control}
                  name="permissions.UpdateMemberRoles"
                  render={({ field }) => (
                    <ErrorPopover
                      open={!!errors.permissions?.UpdateMemberRoles}
                      content={errors.permissions?.UpdateMemberRoles?.message}
                    >
                      <PermissionStatesPill
                        value={field.value}
                        onValueChange={field.onChange}
                        disabled={!isEditingRole}
                      />
                    </ErrorPopover>
                  )}
                />
              </li>

              <li className="flex flex-row items-center gap-2 text-sm">
                <span className="flex-1">Warn Members</span>

                <Controller
                  control={control}
                  name="permissions.WarnMembers"
                  render={({ field }) => (
                    <ErrorPopover
                      open={!!errors.permissions?.WarnMembers}
                      content={errors.permissions?.WarnMembers?.message}
                    >
                      <PermissionStatesPill
                        value={field.value}
                        onValueChange={field.onChange}
                        disabled={!isEditingRole}
                      />
                    </ErrorPopover>
                  )}
                />
              </li>

              <li className="flex flex-row items-center gap-2 text-sm">
                <span className="flex-1">Kick Members</span>

                <Controller
                  control={control}
                  name="permissions.KickMembers"
                  render={({ field }) => (
                    <ErrorPopover
                      open={!!errors.permissions?.KickMembers}
                      content={errors.permissions?.KickMembers?.message}
                    >
                      <PermissionStatesPill
                        value={field.value}
                        onValueChange={field.onChange}
                        disabled={!isEditingRole}
                      />
                    </ErrorPopover>
                  )}
                />
              </li>

              <li className="flex flex-row items-center gap-2 text-sm">
                <span className="flex-1">Ban Members</span>

                <Controller
                  control={control}
                  name="permissions.BanMembers"
                  render={({ field }) => (
                    <ErrorPopover
                      open={!!errors.permissions?.BanMembers}
                      content={errors.permissions?.BanMembers?.message}
                    >
                      <PermissionStatesPill
                        value={field.value}
                        onValueChange={field.onChange}
                        disabled={!isEditingRole}
                      />
                    </ErrorPopover>
                  )}
                />
              </li>

              <li className="flex flex-row items-center gap-2 text-sm">
                <span className="flex-1">Unban Members</span>

                <Controller
                  control={control}
                  name="permissions.UnbanMembers"
                  render={({ field }) => (
                    <ErrorPopover
                      open={!!errors.permissions?.UnbanMembers}
                      content={errors.permissions?.UnbanMembers?.message}
                    >
                      <PermissionStatesPill
                        value={field.value}
                        onValueChange={field.onChange}
                        disabled={!isEditingRole}
                      />
                    </ErrorPopover>
                  )}
                />
              </li>
            </ul>
          </PermissionGroupAccordion>

          <PermissionGroupAccordion header="Emoji">
            <ul className="grid grid-cols-1 gap-x-6 gap-y-2 p-2 sm:grid-cols-2 xl:grid-cols-3">
              <li className="flex flex-row items-center gap-2 text-sm">
                <span className="flex-1">Manage Emojis</span>

                <Controller
                  control={control}
                  name="permissions.ManageEmojis"
                  render={({ field }) => (
                    <ErrorPopover
                      open={!!errors.permissions?.ManageEmojis}
                      content={errors.permissions?.ManageEmojis?.message}
                    >
                      <PermissionStatesPill
                        value={field.value}
                        onValueChange={field.onChange}
                        disabled={!isEditingRole}
                      />
                    </ErrorPopover>
                  )}
                />
              </li>

              <li className="flex flex-row items-center gap-2 text-sm">
                <span className="flex-1">Create Emoji</span>

                <Controller
                  control={control}
                  name="permissions.CreateEmoji"
                  render={({ field }) => (
                    <ErrorPopover
                      open={!!errors.permissions?.CreateEmoji}
                      content={errors.permissions?.CreateEmoji?.message}
                    >
                      <PermissionStatesPill
                        value={field.value}
                        onValueChange={field.onChange}
                        disabled={!isEditingRole}
                      />
                    </ErrorPopover>
                  )}
                />
              </li>

              <li className="flex flex-row items-center gap-2 text-sm">
                <span className="flex-1">Delete Emoji</span>

                <Controller
                  control={control}
                  name="permissions.DeleteEmoji"
                  render={({ field }) => (
                    <ErrorPopover
                      open={!!errors.permissions?.DeleteEmoji}
                      content={errors.permissions?.DeleteEmoji?.message}
                    >
                      <PermissionStatesPill
                        value={field.value}
                        onValueChange={field.onChange}
                        disabled={!isEditingRole}
                      />
                    </ErrorPopover>
                  )}
                />
              </li>
            </ul>
          </PermissionGroupAccordion>

          <PermissionGroupAccordion header="Miscellaneous">
            <ul className="grid grid-cols-1 gap-x-6 gap-y-2 p-2 sm:grid-cols-2 xl:grid-cols-3">
              <li className="flex flex-row items-center gap-2 text-sm">
                <span className="flex-1">Create Invitation</span>

                <Controller
                  control={control}
                  name="permissions.CreateInvitation"
                  render={({ field }) => (
                    <ErrorPopover
                      open={!!errors.permissions?.CreateInvitation}
                      content={errors.permissions?.CreateInvitation?.message}
                    >
                      <PermissionStatesPill
                        value={field.value}
                        onValueChange={field.onChange}
                        disabled={!isEditingRole}
                      />
                    </ErrorPopover>
                  )}
                />
              </li>

              <li className="flex flex-row items-center gap-2 text-sm">
                <span className="flex-1">Read Moderate Log</span>

                <Controller
                  control={control}
                  name="permissions.ReadModerationLogs"
                  render={({ field }) => (
                    <ErrorPopover
                      open={!!errors.permissions?.ReadModerationLogs}
                      content={errors.permissions?.ReadModerationLogs?.message}
                    >
                      <PermissionStatesPill
                        value={field.value}
                        onValueChange={field.onChange}
                        disabled={!isEditingRole}
                      />
                    </ErrorPopover>
                  )}
                />
              </li>
            </ul>
          </PermissionGroupAccordion>
        </Accordion.Root>
      </section>

      {hasPermission(ServerPermission.DeleteRole) &&
        isEditable &&
        role.specialRoleType === SpecialRoleType.None &&
        !isEditingRole && (
          <div className="mt-2 flex flex-row justify-end">
            <AlertDialog
              title="Delete Role"
              subtitle="Never seen again..."
              headerIcon={<BsTrashFill className="size-10 fill-white" />}
              contentClassName="centered-dialog w-128 text-white bg-gray-650 outline-none"
              trigger={
                <button type="button" className="button-theme-danger ml-auto cursor-pointer rounded-md p-2">
                  Delete Role
                </button>
              }
              cancelButton={
                <button type="button" className="button-cursor px-3 py-2">
                  Cancel
                </button>
              }
              actionButton={
                <button
                  type="button"
                  className="button-theme-danger button-cursor rounded-md px-3 py-2"
                  onClick={handleDeleteRole}
                >
                  Delete Role
                </button>
              }
            >
              <div className="p-3">
                Are you sure you want to delete this role? This action cannot be reverted...
              </div>
            </AlertDialog>
          </div>
        )}
    </form>
  );
}

function PermissionGroupAccordion({ header, children }: { header: string; children: ReactNode }) {
  return (
    <Accordion.Item value={header} className="mt-1 rounded-md border-2 border-gray-600">
      <Accordion.Trigger className="hover-highlight w-full cursor-pointer p-2 text-left text-sm text-gray-300">
        {header}
      </Accordion.Trigger>

      <Accordion.Content className="border-t-2 border-t-gray-600">{children}</Accordion.Content>
    </Accordion.Item>
  );
}
