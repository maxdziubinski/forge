# Forge Network

[Handbook](README.md) · [Privacy](../SECURITY.md)

Open these tools with Ctrl+K in Full or Network. Only run diagnostics for systems you own or are authorised to administer.

## Subnet calculator

Choose Inspect, enter `192.0.2.42/27` and press Run. Expect network `192.0.2.32`, mask `255.255.255.224`, broadcast `192.0.2.63` and host range `192.0.2.33` through `192.0.2.62`. The result also shows integer, hex and binary forms. The divider marks the prefix boundary.

![Calculation for a documentation-only IPv4 address](screenshots/network.png)

* A contiguous dotted mask works for IPv4. Use a prefix length for IPv6, e.g. `2001:db8::1/64`. IPv6 has no broadcast. IPv4 /31 and /32 use the whole range.
* For equal subnets choose Split into equal prefixes. Enter `192.0.2.0/24` and put `26` on line two. Expect four /26 networks. A single operation can return up to 1,024 subnets.
* For IPv4 VLSM put `50,20` on the second line of the same /24. The largest request is placed first, giving /26 and /27 blocks. A list that exceeds the available space fails. This is a plan only.

## Network diagnostics

Select Local adapters and click Run to read available names and addresses. Remove private details before sharing. For a local test select Ping, enter `127.0.0.1` and run. A responding host reports timing. DNS addresses resolves a name, Reverse DNS looks up an address and Trace route reports hops up to 24. These actions can send network traffic. Use one authorised host at a time. Missing replies can reflect filtering. DNS addresses does not query arbitrary record types.

## Port reference

Enter `https` or `443` and run the lookup. Expect matching lines from the local Windows services file if present. Leave the field empty for all available entries. A listed service says nothing about whether a port is open.

## MAC manufacturer

Supply your own IEEE MA-L `oui.csv` file on line one and a MAC address on line two. Choose an address whose first three bytes match an assignment in the file. Run to see the matching organisation. The registry is neither distributed nor downloaded. Randomised addresses and missing assignments can produce no useful identification.
