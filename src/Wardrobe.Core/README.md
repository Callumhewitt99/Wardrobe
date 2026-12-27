# Core

Domain entities and controlled values for the owner, wardrobe, processing records, outfits/wear snapshots, and trips/packing. Owner preferences are stored on Owner. OwnerSession supports explicit session revocation.

This project has no EF Core, HTTP, filesystem, or AI SDK dependency. Persistence mapping and ownership/write guards live in Infrastructure; use-case eligibility and feature operations arrive in their work packages.
