This is a multi-repo sample of an online shop, one folder per system.

`architecture/` holds one file per system: its apps, owners, responsibilities, collaborators (who calls whom, and over what protocol) and each annotated class with its members and dependencies (`via` lists the classes in between). Read the relevant file before changes that cross apps, and when you do not know where something is. Then read the source for the exact code.
