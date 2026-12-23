---
type: C4 Component
title: Orders schema
status: stable
groma:
  id: orders-schema
  parent: application-database
  technology: PostgreSQL schema
  color: violet
  icon: table
description: Holds orders, order lines and the Orders migration history.
---

Contains the `orders` and `order_lines` tables. A line stores the Catalog's product identifier with no foreign key to it, and is indexed by product so that open orders for a discontinued product can be found. Only the Orders module reads or writes it.
